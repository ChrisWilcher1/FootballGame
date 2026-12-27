# Ratings probe

What one rating changes on the field when everything else is held still. Every player starts from the same 78 template with no
luck in it, then only the rating under test moves. No Unity needed (.NET 8), and the game itself isn't touched.

    cd Tools/ratings_probe
    dotnet build -c Release -o /tmp/rp -p:BaseIntermediateOutputPath=/tmp/rp_obj/
    dotnet /tmp/rp/ratings_probe.dll curves                          # each rating's own formula at 50 to 99
    dotnet /tmp/rp/ratings_probe.dll pass 8000 60 95 QB.ACC WR.CTH   # pass plays, CPU passer: the rating at 60, then at 95
    dotnet /tmp/rp/ratings_probe.dll person 8000 60 95 QB.ACC        # the same with a simple stand-in for a person throwing
    dotnet /tmp/rp/ratings_probe.dll run 8000 60 95 RB.BTK OL.RBK+STR
    dotnet /tmp/rp/ratings_probe.dll duel 600 70 90 QB.ACC+PWR+AWR+CMP   # whole CPU games, one team at 90, the other at 70
    dotnet /tmp/rp/ratings_probe.dll league 14                       # every league team against every other, 14 times
    dotnet /tmp/rp/ratings_probe.dll throws 8000 QB.ACC 60 80 95     # completions by how far the ball travels (cputhrows: CPU passer)
    dotnet /tmp/rp/ratings_probe.dll where 9                         # league games: how every throw ends, by length, pressure and coverage
    dotnet /tmp/rp/ratings_probe.dll legs 16000 QB.SPD 60 80 95      # the CPU passer's runs, escapes and sacks (Line=60: behind a weak line)
    dotnet /tmp/rp/ratings_probe.dll legs 8000 QB.SPD 90 Play=qbdraw # QB DRAW every snap (Call=cover2: against one defense; DrawAt=0.95 DrawDrop=7.2: as it was)
    dotnet /tmp/rp/ratings_probe.dll draws 1800 90                   # whole games of a fast passer: QB DRAWs a game (DrawOften=0: never called)
    dotnet /tmp/rp/ratings_probe.dll sweep 8000 pass QB.ACC          # one rating at 60, 70, 80, 90 and 95 (pass, person or run)
    dotnet /tmp/rp/ratings_probe.dll lines 4000                      # each offensive line against each defensive line

- Names are `positions.ratings`, joined with `+`: `CB+S.MCV+ZCV`.
- `net` is yards a play with 45 taken off for a turnover. For a defender's rating, lower is better for him.
- 8,000 plays a value is about 7 seconds and gives +/-0.3 on the difference; 600 games is about 25 seconds and gives +/-2 points.
- `Name=value` sets any public number of `Match` or `AttributeConfig`. `-p:Sim=/path/to/Scripts/Sim` measures another version.
- The stand-in never moves in the pocket and never runs, so it says which way a rating pushes, not how a person will do.
- Seeds are fixed: the same version prints the same numbers.

## The rating validation (Validate.cs, Dec 27)
Measures separation, contested catches, block length, broken tackles and yards after contact. Quote the arguments.
- `v:sweep 10000 pass all all "WR.CTH" "*"`: one rating at 60, 70, 80, 90 and 95. `pass` (the computer throws), `person` (the
  stand-in throws), `high` (and the receiver high-points it), `run`, or `hold` (the passer keeps the ball, so routes and
  blocks are seen to their end); then the coverage (`all`, `man`, `zone` or ids), the plays, the rating, the numbers to print.
  `"OL.PBK=60|QB.CMP"` puts a line-up around it.
- `v:cases 10000 run all all "*" "power:RB.BTK=92,RB.AGI=70" "elusive:RB.BTK=66,RB.AGI=94"`: line-ups side by side. Slots
  (X, Z, CBX, MLB) work like positions; `W` is body weight in hundredths.
- `v:games 800 "WR.SPD=90|WR.SPD=60"`: whole games, computer against computer.

`DOTNET_TieredPGO=0` makes it about 30% faster.
