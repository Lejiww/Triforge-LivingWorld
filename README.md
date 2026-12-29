# Living World

**A fan-made mod for [Triforge](https://github.com/Lejiww/Triforge), with no link to Nintendo. Nothing of the game is in it: no ROM, no
music, no map, no sprite.**

Time passes in the game's world: the hours, the seasons, the weather, and the animals that come with them.

- **The day and the night**, with dusk, dawn and the light of Link's lamp. A clock on the screen.
- **Four seasons**, each with its colors: autumn leaves, frost, snow that lies on the ground.
- **The weather of each season**: clouds, rain, storms, snow, blizzards, fog, and the wind in the grass.
- **117 moments of life**, in their own place, season and hour: a fox at dusk, a heron in the marsh, fireflies, a stork on a chimney. Those you
  have seen fill a journal.
- **The sounds of nature** for each land of both worlds.

It is scenery: it adds no enemy, and the story stays the same. In a storm the gusts push Link and the villagers go home; both can be turned off.

## Get it

In Triforge's launcher, on the **Browse** page. It needs Triforge 1.0.4 or newer.

## Use it

In **Options > Mods > Living World**: **Settings** and **Journal**. Everything can be changed or turned off: the length of a day, the seasons, each
weather and how often it comes, how often the animals come, the volume of the sounds. Each game file keeps its own hour, weather and journal.

It asks for nothing on the Internet.

## Build it

On Windows, with the .NET SDK 9 or newer and Triforge on your computer:

```
git clone https://github.com/Lejiww/Triforge-LivingWorld
cd Triforge-LivingWorld
dotnet build
```

The first build asks where your Triforge is, and makes its own copy of it in `.triforge`. Then `dotnet run` plays the game with the mod, and
`dotnet publish -p:PublishProfile=Triforge` makes the mod's `.tfmod` file, in `.triforge\Packages`.

| In `src/` | What it does |
|---|---|
| `LivingWorldMod.cs` | the mod: what it does each frame, what it saves with the game file |
| `Clock.cs`, `Weather.cs`, `Look.cs` | the time, the weather, and the light and the sky they give |
| `Hud.cs`, `Settings.cs` | the clock on the screen, the options |
| `Life/Cards.Light.cs`, `Life/Cards.Dark.cs` | each moment of life: its name, where and when it comes, how it plays |
| `Life/Lives.*.cs`, `Life/Things.cs`, `Life/Lights.cs` | how each animal lives; what the wind and the sky bring; the lights |
| `Life/Director.cs`, `Life/LifeServer.cs` | which moment comes, and when |
| `Life/Journal*.cs` | the journal and its screen |
| `Life/Effects*.cs`, `Life/Shelter.cs`, `Life/Under.cs`, `Life/Sounds.cs` | mist, footprints, smoke; the villagers in a storm; what hides under a bush; the sounds |

Other mods read the hour, the season and the weather through Triforge's API: [`Game.Time`](https://github.com/Lejiww/Triforge/wiki/GameTime)
and [`Game.Weather`](https://github.com/Lejiww/Triforge/wiki/GameWeather).

A bug, an idea: the [Discord server](https://discord.gg/kHYyqwqM4s), or the issues of this repository.

## License

The code, the animals and the icons are under the MIT license, see [LICENSE](LICENSE). The sounds are recordings from
[freesound.org](https://freesound.org), all in the public domain (Creative Commons 0). Their authors, with a link to each recording, are in
[Content/Sounds/CREDITS.txt](Content/Sounds/CREDITS.txt). Thanks to them!
