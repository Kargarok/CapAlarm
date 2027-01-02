# FFXIV plugins

Dalamud plugins for Final Fantasy XIV.

- **Cap Alarm** plays an alarm when a shard, crystal or cluster is close to its 9,999 cap, and again when it is full. You can also watch any other item.
- **Wondrous Odds** shows your chances of 1, 2 and 3 lines inside the Wondrous Tails book, now and after a shuffle.
- **Elite Mark Map** opens the map with your target's spawn spots when you hover over a weekly elite mark bill.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+**, then save:

   ```
   https://raw.githubusercontent.com/Kargarok/FFXIV-Plugins/main/repo.json
   ```
3. Type `/xlplugins`, search for the plugin by name, and install it.

## Cap Alarm

Type `/capalarm` to open it.

The tracker window shows the counts of everything you are tracking. It is off until you tick "Show the tracker window" in `/capalarm`, or type `/capalarm tracker`. It is hidden in duties unless you untick "Hide the tracker window in duties". The gear in its title bar opens the settings.

The Total columns add up what you carry and what your retainers hold. They never set off the alarm. Each retainer's count is from the last time you opened it at a summoning bell. Choose which of shards, crystals and clusters get one in `/capalarm`; only crystals do at first.

## Wondrous Odds

Open the Wondrous Tails book. The odds are at the bottom left, under the help text. Each row lists the chances of at least 1, 2 and 3 lines. Green is better than the shuffle average and orange is worse. There are no settings or commands.

## Elite Mark Map

Hover over a weekly elite mark bill in your key items. The game's map opens on the mark's zone, with a red flag on every spot where it can spawn. The flags stay until the mark is dead, you hover over another elite bill, or you log out. There are no settings or commands.

Spawn spots come from [Hunt Helper](https://github.com/img02/HuntHelper) (MIT license), matched to each mark with the [FFXIV Console Games Wiki](https://ffxiv.consolegameswiki.com/wiki/Category:B_Rank).

## Publishing a new version

Raise `<Version>` in the plugin's `.csproj`, then run `./publish.sh <plugin>` (`CapAlarm`, `WondrousOdds` or `EliteMarkMap`) with the .NET 10 SDK installed and `DALAMUD_HOME` set to a folder of Dalamud files. Commit the result to `main`.
