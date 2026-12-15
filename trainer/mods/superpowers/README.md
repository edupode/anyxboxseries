# Superpowers (mod for Julia's Trainer Mod Loader)

*By edupode (@edupode). Needs a game test by edupode: nothing here has run in the game yet.*

Fly, fire a laser from your eyes, throw everyone around with a shockwave, and stay invincible. The idea comes from
the superhero script mods of GTA V (flight, eye beams, ground smash); the code is written for GTA VI from scratch:
its vectors take two cells, its natives other hashes and its weapons other names.

## Keys

| Key | Power |
|---|---|
| **G** | Flight on or off. **W** flies where the camera looks, **SHIFT** twice as fast; without W you hover. |
| **X** (held) | The eye laser: bullets of a heavy sniper from just ahead of your eyes, where the camera looks. |
| **Z** | A shockwave: on foot, up to 24 ambient people and cars within 15 m. Half a second between uses. |

Keys only work while the game's window is in front.

## superpowers.ini (beside superpowers.dll, optional)

```ini
laser_key = X          ; any letter, digit, F1-F12, NUMPAD0-9, SPACE, SHIFT, CTRL, ALT, MOUSE1-5
smash_key = Z
fly_key = G
invincible = on
laser_weapon = weaponspec_sniper_heavy_default   ; a weapon name of the game
laser_damage = 250
laser_range = 150      ; metres (10 to 500)
smash_radius = 15      ; metres (2 to 40)
smash_force = 40       ; (1 to 200)
fly_speed = 30         ; metres a second (5 to 150)
```

## What still needs checking in the game

The laser's weapon name (if no bullets come out, the log says nothing is wrong: try another `laser_weapon`), the
force kind the shockwave uses, and that flight with gravity off feels right.
