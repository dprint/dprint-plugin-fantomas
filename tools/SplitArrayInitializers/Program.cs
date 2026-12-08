using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Collection = Mono.Collections.Generic.Collection<Mono.Cecil.Cil.Instruction>;

namespace Dprint.Plugins.Fantomas.Tools;

/// <summary>
/// Moves long runs of array literal items in a method into helper methods of a fixed size.
/// </summary>
/// <remarks>
/// The lexer tables that fslex generates are arrays of hundreds of array literals, which the F#
/// compiler initializes in one method. Compiled to Wasm, that method is hundreds of kilobytes,
/// and wasmtime's compiler takes over twenty minutes on it when dprint loads the plugin. Split
/// into many small methods, the same code compiles in about a second.
/// </remarks>
public static class Program
{
    /// <summary>
    /// The fewest items in a run for it to be split.
    /// </summary>
    private const int MinRunLength = 64;

    /// <summary>
    /// The number of items in each helper method.
    /// </summary>
    private const int ChunkSize = 32;

    public static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine(
                "Usage: SplitArrayInitializers <input assembly> <output assembly>"
            );
            return 1;
        }

        using var module = ModuleDefinition.ReadModule(args[0]);
        var splitMethods = new List<string>();
        foreach (var type in module.GetTypes().ToList())
        {
            if (type.HasGenericParameters)
                continue;
            foreach (var method in type.Methods.ToList())
            {
                if (method.HasBody && !method.HasGenericParameters && SplitMethod(method))
                    splitMethods.Add($"{type.FullName}::{method.Name}");
            }
        }
        // the lexer's tables changing shape would make loading the plugin take minutes again
        if (splitMethods.Count == 0)
        {
            Console.Error.WriteLine(
                "error: Found no array initializers to split. The generated lexer probably changed, so update this tool."
            );
            return 1;
        }
        module.Write(args[1]);

        Console.WriteLine($"Split the array initializers of {splitMethods.Count} method(s).");
        foreach (var name in splitMethods)
            Console.WriteLine($"  {name}");
        return 0;
    }

    private static bool SplitMethod(MethodDefinition method)
    {
        var instructions = method.Body.Instructions;
        var targets = GetTargets(method.Body);
        var wasSplit = false;
        var index = 0;
        while (index < instructions.Count)
        {
            var run = GetItemRun(instructions, index, targets);
            if (run.Count < MinRunLength)
            {
                index += Math.Max(1, run.Sum(item => item.Length));
                continue;
            }

            var helperIndex = method.DeclaringType.Methods.Count(m =>
                m.Name.StartsWith(method.Name + "$items", StringComparison.Ordinal)
            );
            var replacement = new List<Instruction>();
            foreach (var chunk in run.Chunk(ChunkSize))
            {
                var helper = CreateHelper(method, chunk, helperIndex++);
                replacement.Add(Instruction.Create(OpCodes.Dup));
                replacement.Add(Instruction.Create(OpCodes.Call, helper));
            }

            var runLength = run.Sum(item => item.Length);
            for (var i = 0; i < runLength; i++)
                instructions.RemoveAt(index);
            for (var i = 0; i < replacement.Count; i++)
                instructions.Insert(index + i, replacement[i]);
            index += replacement.Count;
            wasSplit = true;
        }
        return wasSplit;
    }

    /// <summary>
    /// Creates a method that takes the outer array and stores the items in it.
    /// </summary>
    private static MethodDefinition CreateHelper(
        MethodDefinition method,
        IReadOnlyList<Item> items,
        int helperIndex
    )
    {
        var helper = new MethodDefinition(
            $"{method.Name}$items{helperIndex}",
            MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig,
            method.Module.TypeSystem.Void
        );
        helper.Parameters.Add(new ParameterDefinition(new ArrayType(items[0].ElementType)));
        var il = helper.Body.GetILProcessor();
        foreach (var item in items)
        {
            // the item starts by duplicating the outer array, which is the parameter here
            il.Emit(OpCodes.Ldarg_0);
            foreach (var instruction in item.Instructions.Skip(1))
                il.Append(Clone(instruction));
        }
        il.Emit(OpCodes.Ret);
        method.DeclaringType.Methods.Add(helper);
        return helper;
    }

    /// <summary>
    /// Gets the consecutive items starting at the index that store arrays of the same type.
    /// </summary>
    private static List<Item> GetItemRun(
        Collection instructions,
        int index,
        HashSet<Instruction> targets
    )
    {
        var run = new List<Item>();
        while (TryGetItem(instructions, index, targets) is { } item)
        {
            if (run.Count > 0 && item.ElementType.FullName != run[0].ElementType.FullName)
                break;
            run.Add(item);
            index += item.Length;
        }
        return run;
    }

    /// <summary>
    /// Gets the instructions that store one array literal in the outer array on the stack:
    /// <c>dup; ldc index; ldc length; newarr; [dup; ldtoken; call InitializeArray;] stelem</c>.
    /// </summary>
    private static Item? TryGetItem(
        Collection instructions,
        int index,
        HashSet<Instruction> targets
    )
    {
        Instruction? At(int offset) =>
            index + offset < instructions.Count ? instructions[index + offset] : null;

        if (
            At(0)?.OpCode != OpCodes.Dup
            || !IsLoadInt(At(1))
            || !IsLoadInt(At(2))
            || At(3)?.OpCode != OpCodes.Newarr
        )
        {
            return null;
        }

        var length = 4;
        if (
            At(4)?.OpCode == OpCodes.Dup
            && At(5)?.OpCode == OpCodes.Ldtoken
            && At(6) is { OpCode.Code: Code.Call, Operand: MethodReference callee }
            && callee.Name == "InitializeArray"
            && callee.DeclaringType.FullName == "System.Runtime.CompilerServices.RuntimeHelpers"
        )
        {
            length = 7;
        }

        if (At(length) is not { OpCode.Code: Code.Stelem_Any, Operand: TypeReference elementType })
            return null;
        length++;

        var itemInstructions = Enumerable.Range(0, length).Select(i => At(i)!).ToList();
        // the code that jumps to an instruction in the item would no longer find it
        if (itemInstructions.Skip(1).Any(targets.Contains))
            return null;
        return new Item(itemInstructions, elementType);
    }

    private static bool IsLoadInt(Instruction? instruction)
    {
        return instruction?.OpCode.Code
            is Code.Ldc_I4
                or Code.Ldc_I4_S
                or Code.Ldc_I4_M1
                or Code.Ldc_I4_0
                or Code.Ldc_I4_1
                or Code.Ldc_I4_2
                or Code.Ldc_I4_3
                or Code.Ldc_I4_4
                or Code.Ldc_I4_5
                or Code.Ldc_I4_6
                or Code.Ldc_I4_7
                or Code.Ldc_I4_8;
    }

    /// <summary>
    /// Gets the instructions that are jumped to or start or end an exception handler block.
    /// </summary>
    private static HashSet<Instruction> GetTargets(MethodBody body)
    {
        var targets = new HashSet<Instruction>();
        foreach (var instruction in body.Instructions)
        {
            switch (instruction.Operand)
            {
                case Instruction target:
                    targets.Add(target);
                    break;
                case Instruction[] switchTargets:
                    targets.UnionWith(switchTargets);
                    break;
            }
        }
        foreach (var handler in body.ExceptionHandlers)
        {
            foreach (
                var instruction in new[]
                {
                    handler.TryStart,
                    handler.TryEnd,
                    handler.HandlerStart,
                    handler.HandlerEnd,
                    handler.FilterStart,
                }
            )
            {
                if (instruction != null)
                    targets.Add(instruction);
            }
        }
        return targets;
    }

    private static Instruction Clone(Instruction instruction)
    {
        return instruction.Operand switch
        {
            null => Instruction.Create(instruction.OpCode),
            int value => Instruction.Create(instruction.OpCode, value),
            sbyte value => Instruction.Create(instruction.OpCode, value),
            TypeReference value => Instruction.Create(instruction.OpCode, value),
            FieldReference value => Instruction.Create(instruction.OpCode, value),
            MethodReference value => Instruction.Create(instruction.OpCode, value),
            _ => throw new NotSupportedException(
                $"Unexpected operand in an array item: {instruction.Operand}"
            ),
        };
    }

    private record Item(IReadOnlyList<Instruction> Instructions, TypeReference ElementType)
    {
        public int Length => Instructions.Count;
    }
}
