# TeamAccount

My Team's server: one Unity Cloud Code module with one function, `Sync`. A phone sends its team and gets the server's
answer. The rules are the game's own (`Assets/_Project/Scripts/Franchise/Account`), compiled into the module, so they are
tested without a server in `TeamAccountTests`.

- The team is private player data in Cloud Save (key `team`). Only this module can read or write it.
- The server owns the players and their levels. The owner's choices (name, colors, styles, lineup, season) come from the
  phone and are checked. A season earns nothing.
- `Franchise` changes that alter the saved team or the player list need a new deployment before a game that has them.

Build a `.ccm`, which is a zip of the published files:

    dotnet publish -c Release -r linux-x64 --no-self-contained -o out
    (cd out && zip -r ../TeamAccount.ccm .)

Deploy with Unity's `ugs` CLI, signed in as somebody in the project, to an environment that is not `production` unless the
owner said yes to that:

    ugs config set environment-name test
    ugs deploy TeamAccount.ccm

Then run `TeamServerTests` in an editor started with `-cloudEnvironment test`. Keys and ids stay out of this repository.
