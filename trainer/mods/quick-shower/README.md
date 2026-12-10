# Quick shower (mod for Julia's Trainer Mod Loader)

*By edupode. Needs a game test by edupode: nothing here has run in the game yet.*

Showers take a fraction of the time.

## Design

The plan was to shorten a wait in a `shower` script. There is no such wait: in the 1.0.2.1 scripts "shower" is
a name passed to a task native (`0xD4675837367FB7A5`, handler at rva `0x044BE0A0`), the same one that gets
"bedroom" and "handover". Its handler reads four number cells and then the ped.

The mod hooks that handler (its first six bytes, `push rsi; push rdi; sub rsp,48h`, move into the hook's stub, and
the stub hands the handler's call context to the mod). When one of the four numbers is the hash of "shower", every
other number that reads as a duration in milliseconds (half a second to ten minutes) is multiplied by `speed`
(never below a quarter second) before the handler reads it.

Which of the numbers is a duration is not known yet, so every shower call is logged with its numbers before and
after, and the first 20 calls that are not a shower too. The mod checks the handler's bytes and its native hash
before it hooks anything.

## quick-shower.ini (beside quick-shower.dll, optional)

```ini
speed = 0.15   ; what each duration is multiplied by (0.05 to 1)
```

## What still needs checking in the game

Whether the shower's length is one of those numbers at all. If the log shows a shower call with nothing cut, the
length lives elsewhere (an animation, the script itself) and the next version follows the numbers the log gives.
