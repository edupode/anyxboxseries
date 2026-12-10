# Gravity Gun (mod for Julia's Trainer Mod Loader)

*By edupode (@edupode). Needs a game test: nothing here has run in the game yet.*

Grab the person or car the camera points at, carry it in the air in front of you and throw it. The idea comes
from the gravity gun script mods of GTA V; the code is written for GTA VI.

| Key | |
|---|---|
| **T** | grab what you look at (60 m at most); press again to drop it |
| **Y** | throw what you hold where you look |

Not while you are in a car. `gravity-gun.ini` (optional):

```ini
grab_key = T
throw_key = Y
range = 60          ; metres (5 to 200)
hold_distance = 7   ; how far in front of the camera it floats (3 to 30)
throw_speed = 60    ; metres a second (5 to 200)
```
