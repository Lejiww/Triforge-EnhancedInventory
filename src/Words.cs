using System;
using System.Collections.Generic;
using Triforge.Api;

namespace EnhancedInventory;

/// <summary>The ring's words, in French when the game played is a French version, in English otherwise.</summary>
internal static class Words
{
    private static bool French => Game.Edition.Language.StartsWith("fr", StringComparison.OrdinalIgnoreCase);

    // (the titles are in the menu's capitals, which have no accents)
    public static string Item => French ? "OBJET" : "ITEM";
    public static string Bottle => French ? "FLACON" : "BOTTLE";
    public static string Equipment => French ? "EQUIPEMENT" : "EQUIPMENT";
    public static string Pendants => French ? "PENDENTIFS" : "PENDANTS";
    public static string Crystals => French ? "CRISTAUX" : "CRYSTALS";
    public static string NoItem => French ? "Aucun objet" : "No item yet";
    public static string Turn => French ? "Tourner" : "Turn";
    public static string Take => French ? "Choisir" : "Choose";
    public static string Close => French ? "Fermer" : "Close";
    public static string Pages => "Pages";
    public static string Touch => French ? "Touchez un objet" : "Touch an item";
    public static string ItemsPage => French ? "Objets" : Game.Items.Inventory.GamePageTitle;

    /// <summary>One of the game's items' names (the API gives them in English).</summary>
    public static string NameOf(string english) => French && kFrench.TryGetValue(english, out var name) ? name : english;

    private static readonly Dictionary<string, string> kFrench = new()
    {
        ["Bow"] = "Arc",
        ["Silver bow"] = "Arc d'argent",
        ["Boomerang"] = "Boomerang",
        ["Magic boomerang"] = "Boomerang magique",
        ["Hookshot"] = "Grappin",
        ["Bombs"] = "Bombes",
        ["Mushroom"] = "Champignon",
        ["Magic powder"] = "Poudre magique",
        ["Fire rod"] = "Baguette de feu",
        ["Ice rod"] = "Baguette de glace",
        ["Bombos medallion"] = "Médaillon Bombos",
        ["Ether medallion"] = "Médaillon Ether",
        ["Quake medallion"] = "Médaillon Quake",
        ["Lamp"] = "Lanterne",
        ["Magic hammer"] = "Marteau magique",
        ["Shovel"] = "Pelle",
        ["Flute"] = "Flûte",
        ["Bug-catching net"] = "Filet à papillons",
        ["Book of Mudora"] = "Livre de Mudora",
        ["Cane of Somaria"] = "Canne de Somaria",
        ["Cane of Byrna"] = "Canne de Byrna",
        ["Magic cape"] = "Cape magique",
        ["Magic mirror"] = "Miroir magique",
        ["Empty bottle"] = "Flacon vide",
        ["Red potion"] = "Potion rouge",
        ["Green potion"] = "Potion verte",
        ["Blue potion"] = "Potion bleue",
        ["Fairy"] = "Fée",
        ["Bee"] = "Abeille",
        ["Good bee"] = "Bonne abeille",
    };
}
