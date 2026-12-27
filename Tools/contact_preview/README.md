# Contact preview

Runs the real match and the real contact code (ContactDirector, FallingBody, PlayerAnimator, the player mesh) without Unity, on .NET 8, and draws it in software. For tuning tackles; it is not the game's look.

    dotnet build                                                     # needs the .NET 8 SDK; -p:Scripts=<folder> builds it on another version
    /tmp/contact_preview/bin/contact_preview list 11                 # the hits in game seed 11, by tick
    ./film.sh 11 18461 hit.mp4                                       # one of them as a video and a sheet of stills
    /tmp/contact_preview/bin/contact_preview clip 2 1.65 out.rgb     # a snap of Phase2FilmTests (1-10) at that second of the play
    /tmp/contact_preview/bin/contact_preview stats 11 1              # how falls behave over a whole game
    /tmp/contact_preview/bin/contact_preview wraps 11 6 | tail       # wrap tackles: feet, hands, lean (add "each" for one line a wrap)
    /tmp/contact_preview/bin/contact_preview numbers 11 60           # jersey numbers: how far they stand off the cloth as he bends
    /tmp/contact_preview/bin/contact_preview hold 11 1 | tail -1    # every frame drawn twice, the second with no time passing (coach cam, audible, pause): nobody may move
    /tmp/contact_preview/bin/contact_preview drop 200                # bodies thrown at the turf: all must end up lying
    /tmp/contact_preview/bin/contact_preview trace 11 18461 4 5      # one man's joints, every 5 ticks

It needs /tmp/contact_preview/parts.raw for the uniform colours: the red channel of Resources/Players/player_parts.bytes as raw bytes.
