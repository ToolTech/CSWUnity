# Viewer reference {.appendix}

This appendix is the quick reference of the CSWReference viewer: its keys,
its command line options and the launchers of the viewer player.

## Keys

| Key | Action |
| --- | --- |
| Click | Pick the surface |
| 1 to 9 | Activate the motion model with that number |
| F2 | Next motion model |
| Home | Return to the home pose |
| O | Fly to the overview of the map origin |
| T | Fly to the picked point |
| G | Start or stop the demo flight |
| I | Invert the mouse; saved in `PlayerPrefs` as `CSWViewer.InvertMouse` |
| H | Show or hide the HUD |
| F1 | Show or hide the diagnostics overlay |
| F2, F3 (overlay visible) | Reset the overlay measurements, toggle VSync |
| Esc | Quit a player; not in the editor and not during the demo flight |

The motion models also use the navigation keys of `CSW.Input`, among them W,
A, S, D, Q, E, the arrow keys, Page Up, Page Down and Space, and the mouse
buttons and wheel. Their bindings depend on the model's input profile and
are described in the CSW.Navigation C# Programmer's Manual.

## Command line options

| Option | Effect |
| --- | --- |
| `-csw-tour` | Runs the scripted tour and logs the HUD of each step |
| `-csw-tour-capture <folder>` | Runs the tour, saves a screenshot of each step in the folder and quits |
| `-csw-demo` | Starts the figure-eight demo flight in the first scene |
| `-csw-demo-speed <m/s>` | Ground speed of the demo flight |
| `-csw-demo-size <m>` | Half the east-west extent of the eight |
| `-csw-demo-altitude <m>` | Height above the map origin |
| `-csw-demo-pitch <degrees>` | View angle above the horizon |
| `-csw-demo-infinite <1 or 0>` | Infinite far plane on or off |

## Tour steps

| Step | Shows |
| --- | --- |
| 01-start | The start view, eight seconds after the first committed frame |
| 02-overview | The overview of the map origin |
| 03-model-n | Each registered motion model |
| 04-pick | The farthest hit of picks from 0.9 to 0.5 of the view height |
| 05-fly-to-pick | The view after the fly-to the pick |
| 06-demo-flight | The demo flight after 15 seconds |
| 07-navigation | Navigation after the demo flight |
| 08-invert-mouse | The inverted mouse round trip through `CSW.Input` |

## Player

The menu *CSWUnity > Build Viewer Player* builds `Builds/CSWUnity-Viewer`:

| File | Content |
| --- | --- |
| `CSWUnity.exe` | The Windows player of the scenes in the build settings |
| `config.xml` | A copy of the project's `config.xml`, read from the player folder |
| `Start Viewer.cmd` | Starts the viewer |
| `Start Tour.cmd` | Starts the viewer with `-csw-tour` |
| `Start Demo.cmd` | Starts the viewer with `-csw-demo` |

The launchers pass extra arguments on, for example
`"Start Demo.cmd" -csw-demo-speed 120`.
