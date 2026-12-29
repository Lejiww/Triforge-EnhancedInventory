# Enhanced inventory

**A fan-made mod for [Triforge](https://github.com/Lejiww/Triforge), with no link to Nintendo. Nothing of the game is in it: no ROM, no
music, no map, no sprite.**

Start opens a ring of your items around Link, in place of the game's item menu. Each bottle is apart, and beside the ring you see your
equipment, pendants, crystals, rupees, bombs, arrows, keys and pieces of heart.

## Get it

In Triforge's launcher, on the **Browse** page. It needs Triforge 1.0.0 or newer.

## Use it

- **Start** opens the ring. **Left** and **right** turn it, or the mouse wheel.
- **A**, **Y** or **Start** puts the chosen item on Y and closes the ring. **B** closes it and changes nothing. With a mouse or a finger,
  point at an item.
- **L** and **R** turn to the inventory pages of your other mods, when they have some.

In **Options > Mods > Enhanced inventory**: the ring on or off, how fast it moves, how dark the game gets behind it, the equipment shown or not.

It asks for nothing on the Internet.

## Build it

On Windows, with the .NET SDK 9 or newer and Triforge on your computer:

```
git clone https://github.com/Lejiww/Triforge-EnhancedInventory
cd Triforge-EnhancedInventory
dotnet build
```

The first build asks where your Triforge is, and makes its own copy of it in `.triforge`. Then `dotnet run` plays the game with the mod, and
`dotnet publish -p:PublishProfile=Triforge` makes the mod's `.tfmod` file, in `.triforge\Packages`.

| File | What it does |
|---|---|
| `src/EnhancedInventoryMod.cs` | the mod: Start opens the ring, the options |
| `src/RingScreen.cs` | the ring, the equipment beside it, the other mods' pages |

The pictures of the items come from the player's own game while it runs. A mod adds a page of its own with
`Game.Items.Inventory.AddPage` ([its documentation](https://github.com/Lejiww/Triforge/wiki/Inventory)).

A bug, an idea: the [Discord server](https://discord.gg/kHYyqwqM4s), or the issues of this repository.

## License

MIT, see [LICENSE](LICENSE).
