# Orchestra seating

A seating planner for an orchestra: arrange chairs on curved or straight rows, draw the real stage in metres, seat musicians by name, see what does not fit, and export the chart as PDF or PNG.

## Website

https://csukisz.github.io/orchestra-seating/

GitHub Pages serves `index.html` from the `main` branch, so every push to `main` updates the site. The website saves charts and musicians only in the browser you use. Nothing you enter is sent to GitHub. Use **Charts**, **Save a backup** to keep a copy or move to another device.

## Lines and stages

- **Lines:** add a line around the conductor, a straight line or a free curve. Lines snap to straight and to circles around the conductor while you drag; hold Alt to turn snapping off. Chairs and whole sections move to another line by dragging or with **Move to line**.
- **Stage:** draw the outline, type lengths, and curve any side with its white handle.
- **Known stages:** published sizes of Hungarian halls, each with its source. They are in `VENUES` in `index.html`. Check them against the hall's own plan; halls that publish no stage size are named there without one.

## Windows program

`OrchestraSeating.exe` opens the planner in your normal browser. It needs no installation and no internet connection.

- It keeps running as an icon near the clock. Right-click the icon to open the planner again or to quit.
- Charts and musicians are saved in `Documents\Orchestra seating\seating.json`. The version before the last save is next to it as `seating.json.bak`.
- Only this computer can reach it.

### Build it

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is `dist\OrchestraSeating.exe`. The build uses the C# compiler that comes with Windows (.NET Framework 4), so there is nothing to install.

## Files

| File | What it is |
| --- | --- |
| `index.html` | The whole planner: page, style and code. It also works on its own when opened in a browser, saving in that browser. |
| `desktop/Program.cs` | The Windows program: serves the page locally, saves the file, shows the icon. |
| `desktop/app.ico` | The program icon. |
| `build.ps1` | Builds the program. |

## Moving charts between copies

Under **Charts**, use **Save a backup** in one copy and **Open a backup** in the other. Nothing already there is overwritten.

## Settings for testing

- `ORCHESTRA_SEATING_DATA`: environment variable naming another folder for the saved file.
- `--no-browser`: start without opening the browser.
