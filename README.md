![Enhanced inventory](Package/banner.png)

# Enhanced inventory

**A fan-made mod for [Triforge](https://github.com/Lejiww/Triforge), with no link to Nintendo. Nothing of the game is in it: no ROM, no
music, no map, no sprite.**

Press **Start**: a ring of your items opens around Link, in place of the game's item menu. Turn it, press **A**, and the item is on Y.

- **In the look of the game's own menu**: its boxes, its blinking cursor, its letters and its colors, in square, sharp pixels.
- **All your items at a glance**, the chosen one in the cursor with its name in a box.
- **In French with a French version of the game**, in English with the others.
- **Each bottle apart**, with what it holds: no other menu to open.
- **Your equipment beside the ring**: sword, shield, tunic, pendants, crystals, rupees, bombs, arrows, keys and pieces of heart.
- **The items and the pages of your other mods** in the same place: L and R turn the pages.
- **Made for every way to play**: a controller, the keyboard, the mouse, or a finger on a phone.

It asks for nothing on the Internet, and adds nothing to your saves.

## Get it

In Triforge's launcher, on the **Browse** page. It needs Triforge 1.0.0 or newer. There is nothing to set up.

## First steps

| Button | What it does |
|---|---|
| **Start** | Opens the ring |
| **Left**, **Right** | Turn it |
| **A**, **Y** or **Start** | Puts the chosen item on Y, and closes the ring |
| **B** | Closes it and changes nothing |
| **L**, **R** | Turn to the pages of your other mods |

With a mouse, click an item. On a phone, touch it.

In **Options > Mods > Enhanced inventory**: the ring on or off, its speed, how dark the game gets behind it, the equipment shown or not.

## The guide

Everything is explained in the **[wiki](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki)**:

| Page | What you find there |
|---|---|
| [The ring](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/The-Ring) | What is in it, and what its marks mean |
| [Controls](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/Controls) | Controller, keyboard, mouse and phone |
| [The equipment beside it](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/The-Equipment) | What each part shows |
| [Pages of other mods](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/Pages-of-Other-Mods) | Their items and their pages |
| [Settings](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/Settings) | The four settings, and what they are at first |
| [For mod authors](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/For-Mod-Authors) | An item or a page of your own mod in the inventory |

## Build it

You need the .NET SDK 9 or newer and Triforge on your computer (Windows, Linux or macOS):

```
git clone https://github.com/Lejiww/Triforge-EnhancedInventory
cd Triforge-EnhancedInventory
dotnet build
```

The first build asks where your Triforge is, and makes its own copy of it in `.triforge`. Then `dotnet run` plays the game with the mod, and
`dotnet publish -p:PublishProfile=Triforge` makes the mod's `.tfmod` file. [Building from source](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/Building-from-Source)
says the rest.

| File | What it does |
|---|---|
| `src/EnhancedInventoryMod.cs` | the mod: Start opens the ring, the settings |
| `src/RingScreen.cs` | the ring, the equipment beside it, the pages of the other mods |
| `src/GameLook.cs` | the boxes, the cursor and the letters of the game's menu |
| `src/Words.cs` | the ring's words, in English and in French |

The pictures of the items, the boxes and the letters come from the player's own game while it runs.


## Questions, bugs, ideas

[Questions and problems](https://github.com/Lejiww/Triforge-EnhancedInventory/wiki/Questions-and-Problems) first, then the
[Discord server](https://discord.gg/kHYyqwqM4s) or the [issues](https://github.com/Lejiww/Triforge-EnhancedInventory/issues) of this repository.

## License

The code is under the MIT license, see [LICENSE](LICENSE).
