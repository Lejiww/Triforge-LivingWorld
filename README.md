<img src="Package/icon.png" alt="Living World" width="128">

# Living World

**A fan-made mod for [Triforge](https://github.com/Lejiww/Triforge), with no link to Nintendo. Nothing of the game is in it: no ROM, no
music, no map, no sprite.**

Time passes in the game's world: the hours, the seasons, the weather, and the animals that come with them.

- **The day and the night**, with dusk, dawn and the light of Link's lamp. A clock on the screen.
- **Four seasons**, each with its colors: autumn leaves, frost, snow that lies on the ground.
- **The weather of each season**: clouds, rain, storms, snow, blizzards, fog, and the wind in the grass.
- **117 moments of life**, in their own place, season and hour: a fox at dusk, a heron in the marsh, fireflies, a stork on a roof. Those you
  have seen fill a journal.
- **The sounds of nature** for each land of both worlds.

It is scenery: it adds no enemy, and the story stays the same. In a storm the gusts push Link and the villagers go home; both can be turned off.
It asks for nothing on the Internet.

## Get it

In Triforge's launcher, on the **Browse** page. It needs Triforge 1.0.9 or newer.

## First steps

1. Play. A new game opens on its night of storm; the clock appears once Zelda is safe at the sanctuary. In a game file already past that point it is
   8:00, on the first day of spring.
2. Look at the top of the screen, under the rupees, the bombs and the arrows: the season and its day, the weather, the hour. A day lasts 20 minutes.
3. Stand still near an animal: it lets you come closer. The first time you see one, it goes into your journal.
4. Open **Options > Mods > Living World** for the **Settings** and the **Journal**. In **Settings**, the page **Try it** gives the night, a season, a
   weather or an animal at once.

Each game file keeps its own hour, weather and journal.

## The settings in short

| Page | What you choose there |
|---|---|
| The first page | How long a day and a night last, whether time passes indoors, whether the world map follows |
| **Clock on the screen** | What the clock shows, in 24 or 12 hours |
| **Night** | How dark it gets, the light of the lamp, the endless night of the Dark World |
| **Seasons** | All four, only one, or none; how long they last; their colors; the snow |
| **Weather** | How often each weather comes and how strong it is, the lightning, the wind that pushes Link, the sound of the rain |
| **Life** | How often each kind of animal comes, the notices of the journal, the volume of the sounds |

[Settings](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Settings) has every line, with its choices and its first value.

## The guide

Everything is explained in the **[wiki](https://github.com/Lejiww/Triforge-LivingWorld/wiki)**:

| Page | What you find there |
|---|---|
| [Installation](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Installation) | Get the mod, update it, remove it |
| [Time and night](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Time-and-Night) | The clock, the length of a day, the night and the lamp, the Dark World |
| [Seasons](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Seasons) | What each season changes, the snow |
| [Weather](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Weather) | Which weather comes and when, what a storm does |
| [Moments of life](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Moments-of-Life) | How they come, how to see more or fewer of them, where to look for each |
| [The journal](https://github.com/Lejiww/Triforge-LivingWorld/wiki/The-Journal) | Its pages, its buttons, its achievements |
| [Sounds](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Sounds) | What is heard in each land |
| [Playing together](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Playing-Together) | Who decides what in a game with several players |
| [With other mods](https://github.com/Lejiww/Triforge-LivingWorld/wiki/With-Other-Mods) | The hour, the season and the weather, read by your own mod |
| [Changing the animals](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Changing-the-Animals) | Repaint an animal |
| [Versions](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Versions) | What each version brought |

## Build it

You need the .NET SDK 9 or newer and Triforge on your computer (Windows, Linux or macOS):

```
git clone https://github.com/Lejiww/Triforge-LivingWorld
cd Triforge-LivingWorld
dotnet build
```

The first build asks where your Triforge is, and makes its own copy of it in `.triforge`: never share that folder, it holds the data made from your game.
Then `dotnet run` plays the game with the mod, and `dotnet publish -p:PublishProfile=Triforge` makes the mod's `.tfmod` file.
[Building from source](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Building-from-Source) says the rest.

| In `src/` | What it does |
|---|---|
| `LivingWorldMod.cs` | The mod: what it does each frame, what it saves with the game file |
| `Clock.cs`, `Weather.cs`, `Look.cs` | The time, the weather, and the light and the sky they give |
| `Hud.cs`, `Settings.cs` | The clock on the screen, the settings |
| `Life/Cards.Light.cs`, `Life/Cards.Dark.cs` | Each moment of life: its name, where and when it comes, how it plays |
| `Life/Lives.*.cs`, `Life/Things.cs`, `Life/Lights.cs` | How each animal lives; what the wind and the sky bring; the lights |
| `Life/LifeServer.cs`, `Life/Director.cs` | Which moment comes and when; its play on the screen |
| `Life/Journal*.cs` | The journal and its screen |
| `Life/Effects*.cs`, `Life/Shelter.cs`, `Life/Under.cs`, `Life/Sounds.cs` | Mist, footprints, smoke; the villagers in a storm; what hides under a bush; the sounds |

## Questions, bugs, ideas

[Questions and problems](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Questions-and-Problems) first, then the
[Discord server](https://discord.gg/kHYyqwqM4s) or the [issues](https://github.com/Lejiww/Triforge-LivingWorld/issues) of this repository.

## Credits and license

The code and the animals are under the MIT license, see [LICENSE](LICENSE).

The icons of the clock (the seasons, the weathers, the moon) are drawn by **Pinsel**. Thank you!

The sounds are recordings from [freesound.org](https://freesound.org), all in the public domain (Creative Commons 0). Thanks to their authors: they are
all named, with a link to each recording, in [Credits](https://github.com/Lejiww/Triforge-LivingWorld/wiki/Credits) and in
[Content/Sounds/CREDITS.txt](Content/Sounds/CREDITS.txt).
