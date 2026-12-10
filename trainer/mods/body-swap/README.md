# Body Swap (mod for Julia's Trainer Mod Loader)

*By edupode (@edupode). Needs a game test: nothing here has run in the game yet.*

Take the look of the person nearest to you, and go back to your own character. The idea comes from the model
changer script mods of GTA V. GTA VI names its models with 64-bit hashes, and their names are not known, so
instead of a list of names this mod takes the model of a person standing near you.

| Key | |
|---|---|
| **F6** | become the person nearest to you (30 m at most) |
| **F7** | back to your own character |

`body-swap.ini` (optional):

```ini
swap_key = F6
back_key = F7
```

If the game cannot load the model within 5 seconds, the swap is given up (written in the log).
