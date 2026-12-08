#r "nuget: Fake.Core.Target, 6.0.0"
#load "helpers.fsx"

open System.IO

let root = __SOURCE_DIRECTORY__
let projects = Directory.GetFiles(root, "*.fsproj", SearchOption.AllDirectories)

let run (command: string) (args: string list) =
    let info = System.Diagnostics.ProcessStartInfo(command, String.concat " " args)
    use proc = System.Diagnostics.Process.Start info
    proc.WaitForExit()

    if proc.ExitCode <> 0 then
        failwithf "%s failed with %d" command proc.ExitCode

for project in projects do
    printfn "Building %s" (Path.GetFileName project)
    run "dotnet" [ "build"; project; "-c"; "Release" ]

let summary =
    projects
    |> Array.groupBy Path.GetDirectoryName
    |> Array.map (fun (dir, files) -> dir, files.Length)
    |> Map.ofArray

summary |> Map.iter (fun dir count -> printfn $"{dir}: {count}")
