# H Desktop Clock

A floating glass desktop clock for Windows, with world clocks for 120 cities. One small exe, fully offline, nothing to install.

Made for Windows 10 (1903 or later) and Windows 11. Tested on Windows 11 so far.

## Use it

Build it once (see below), then run `dist\H Desktop Clock.exe`.

| To do this | Do this |
| --- | --- |
| Move | Drag the clock, or use the arrow keys after clicking it (Shift moves 10 pixels) |
| Resize | Drag a corner, scroll over it, or set the height in Settings |
| Add a clock for another city | Settings, New, then pick the city under City or time zone. Type a city or country, then press Enter or click |
| Full screen | Double-click. Double-click or Esc to leave |
| Menu | Right-click the clock or the tray icon |
| Close one of several clocks | Point at it and click the X in its top right corner |
| Settings | Click the tray icon, or run the exe again |
| Get a click-through clock back | Tray icon, or run the exe again |

Settings and saved themes live in the `data` folder beside the exe. Copy the folder to move everything to another PC.
If that folder cannot be written to, `%APPDATA%\H Desktop Clock` is used instead.

## Build it

`build.cmd` makes `dist\H Desktop Clock.exe`. `build.cmd test` builds and runs the tests, which briefly open clocks on your screen.
It needs Visual Studio Build Tools with the C# compiler, and downloads nothing.

## Add a theme

1. Write a class in `src\Themes` that implements `IClockTheme` (`GlassTheme.cs` is the example).
2. Add it to the list in `src\Themes\ThemeRegistry.cs`.

A theme says how wide it is, draws three layers (plate, time, detail), and lists its ready-made looks: the default first, the recommended one second. Sizes are in units where every clock is 180 tall, so scaling is automatic.

## Add a city

Add it to the line of its time zone in `src\Core\Cities.cs`. Daylight saving rules come from Windows.

## Where things are

- `src\Core`: settings, storage, time, and the geometry of moving and resizing
- `src\Rendering`: fonts and drawing shared by all themes
- `src\Themes`: the clock faces
- `src\UI`: the clock window and the settings window
- `src\Native`: Windows calls, tray icon, start with Windows
- `previews`: the first design drafts

## License

MIT. See [LICENSE](LICENSE).
