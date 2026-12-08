namespace Shop.Inventory

open System
open System.Collections.Generic

/// The kind of an item.
[<RequireQualifiedAccess>]
type Category =
    | Food
    | Tool of weightKg: float
    | Other of string

type Item =
    { Name: string
      Price: decimal
      Quantity: int
      Category: Category }

    member this.Total = this.Price * decimal this.Quantity

[<Struct>]
type Range = { From: int; To: int }

exception OutOfStock of string

type IWarehouse =
    abstract Add: Item -> unit
    abstract TryFind: name: string -> Item option

type Warehouse(name: string, ?capacity: int) =
    let items = Dictionary<string, Item>()
    let capacity = defaultArg capacity 100
    let mutable changes = 0

    member _.Name = name
    member val Created = DateTime.UtcNow with get, set

    member this.Add(item: Item) =
        if items.Count >= capacity then
            invalidOp $"{name} is full"
        items[item.Name] <- item
        changes <- changes + 1

    member this.Remove(name: string, amount: int) : Result<Item, string> =
        match items.TryGetValue name with
        | true, item when item.Quantity >= amount ->
            let updated = { item with Quantity = item.Quantity - amount }
            items[name] <- updated
            Ok updated
        | true, _ -> Error "not enough"
        | false, _ -> raise (OutOfStock name)

    interface IWarehouse with
        member this.Add item = this.Add item

        member _.TryFind name =
            match items.TryGetValue name with
            | true, item -> Some item
            | _ -> None

    static member Empty = Warehouse("empty", 0)

module Pricing =
    let private taxRate = 0.2m

    let inline applyTax (price: decimal) = price * (1m + taxRate)

    let rec sumPrices (items: Item list) =
        match items with
        | [] -> 0m
        | head :: tail -> head.Total + sumPrices tail

    let discount (percent: decimal) =
        fun (item: Item) -> { item with Price = item.Price * (1m - percent / 100m) }

    let describe item =
        match item.Category with
        | Category.Food -> "food"
        | Category.Tool weight when weight > 10.0 -> sprintf "heavy tool (%.1f kg)" weight
        | Category.Tool _ -> "tool"
        | Category.Other other -> other.ToUpperInvariant()

    let cheapest (items: Item seq) =
        items
        |> Seq.filter (fun item -> item.Quantity > 0)
        |> Seq.sortBy (fun item -> item.Price, item.Name)
        |> Seq.tryHead

    let report items =
        [ for item in items do
              if item.Quantity > 0 then
                  yield $"%s{item.Name}: %M{item.Price}"
          yield "end" ]

    let totals =
        [| 1..10 |]
        |> Array.map (fun i -> i * i)
        |> Array.fold (+) 0

module Async =
    let loadAll (load: string -> Async<Item>) names =
        async {
            let! items = names |> List.map load |> Async.Parallel
            use _ = { new IDisposable with member _.Dispose() = () }

            try
                return items |> Array.sumBy (fun item -> item.Total)
            finally
                printfn "loaded %d" items.Length
        }

    let retry times (work: unit -> Async<'T>) : Async<'T> =
        let rec loop attempt =
            async {
                try
                    return! work ()
                with ex when attempt < times ->
                    do! Async.Sleep(100 * attempt)
                    return! loop (attempt + 1)
            }

        loop 1

#if DEBUG
module Debug =
    let log message = eprintfn "[debug] %s" message
#else
module Debug =
    let log (_: string) = ()
#endif

[<AutoOpen>]
module Operators =
    let (|Positive|Negative|Zero|) value =
        if value > 0 then Positive
        elif value < 0 then Negative
        else Zero

    let (>>=) result binder = Result.bind binder result

    let units<'T when 'T: comparison> (values: 'T list) = values |> List.distinct |> List.sort

    [<Measure>]
    type kg

    let weight = 5.0<kg>
    let tuple = (1, "two", 3.0)
    let struct (a, b) = struct (1, 2)
    let chars = [ 'a'; '\n'; '\'' ]
    let text = """triple "quoted" string"""
    let verbatim = @"C:\path"
    let bytes = "abc"B
    let numbers = (0x1F, 0b101, 1_000_000L, 1.5e3, 2uy)
