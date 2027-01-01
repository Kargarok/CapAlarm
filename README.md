# Cap Alarm

A Dalamud plugin for Final Fantasy XIV. It plays an alarm when a shard, crystal or cluster is close to its 9,999 cap, and again when it is full. You can also watch any other item.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+**, then save:

   ```
   https://raw.githubusercontent.com/Kargarok/CapAlarm/main/repo.json
   ```
3. Type `/xlplugins`, search for **Cap Alarm**, and install it.
4. Type `/capalarm` to open it.

## Tracker window

It shows the counts of everything you are tracking. It is off until you tick "Show the tracker window" in `/capalarm`, or type `/capalarm tracker`. It is hidden in duties unless you untick "Hide the tracker window in duties". The gear in its title bar opens the settings.

## Publishing a new version

Raise `<Version>` in `CapAlarm/CapAlarm.csproj`, then run `./publish.sh CapAlarm` with the .NET 10 SDK installed and `DALAMUD_HOME` set to a folder of Dalamud files. Commit the result to `main`.
