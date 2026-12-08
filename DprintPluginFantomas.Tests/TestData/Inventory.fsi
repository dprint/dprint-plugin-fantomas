namespace Shop.Inventory

open System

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

    member Total: decimal

exception OutOfStock of string

type IWarehouse =
    abstract Add: Item -> unit
    abstract TryFind: name: string -> Item option

type Warehouse =
    new: name: string * ?capacity: int -> Warehouse
    member Name: string
    member Created: DateTime with get, set
    member Add: item: Item -> unit
    member Remove: name: string * amount: int -> Result<Item, string>
    interface IWarehouse
    static member Empty: Warehouse

module Pricing =
    val inline applyTax: price: decimal -> decimal
    val sumPrices: items: Item list -> decimal
    val discount: percent: decimal -> (Item -> Item)
    val describe: item: Item -> string
    val cheapest: items: Item seq -> Item option
    val report: items: Item seq -> string list
    val totals: int
