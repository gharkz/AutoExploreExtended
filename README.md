# AutoExplore Extended

An Elin mod that extends [Yuof's AutoExplore](https://steamcommunity.com/sharedfiles/filedetails/?id=3365829584) to use more tools, and adds a settings window for all of it. Requires AutoExplore.

## Tools
- **Crowbar or lockpick:** opens locked containers you may legally open (chests, clam shells and the like).
- **Practice chests:** holding a crowbar or lockpick, it works every practice chest on the map for lockpicking practice. No pry damage, no lockpick charges used.
- **Shears:** shears every shearable animal.
- **Shovel:** digs up floors and tracks, in Gather or Mining mode. Platforms and bridges are skipped by default (digging a raised platform out from under you can leave you stuck); toggle in the settings.
- **Optional:** dig tracks while mining, swapping to your best shovel and back.

## Multi-tool mode
One pass over the map for several tools: AutoExplore swaps to your best carried tool for each job (sickle, axe,
pickaxe, shovel, shears, lockpick, crowbar). Named presets pick the tools; the sickle goes first on anything it can
reap, and lockpicks go before the crowbar. Presets join AutoExplore's mode key after Combined, or cycle with their own key.

## Settings window
System > Mod > AutoExplore Extended, or middle-click yourself. Every AutoExplore setting in one place, saved to AutoExplore's own config; changes apply immediately, no game restart needed. Hover a setting to see what it does.

## Blast mining
- Hold flam or mega flam in Mining or Combined mode: AutoExplore blasts walls from a safe distance instead of digging them.
- Takes up the softest stack that breaks the walls there (ore veins included); refills from the next stack like lockpicks. Setting: only the kind in hand, or both kinds.
- Stops with a message when no flam left can break the walls, or the pack is too full to swap stacks. Never in towns or on your own land.
- Other mods can register their own blast tools: `AutoExploreExtended.BlastTools.Register(new BlastTool { ... })`.

## Filters
- Named restriction lists for gathering, mining and pickup.
- Material filters per tool (pickaxe, axe, shovel): blacklist or whitelist.
- Pickup filter by item kind: leave heavy loot behind (blacklist), or pick up only what you list (whitelist).
- Wildcards in every list, following AutoExplore's rules: `*grass*` matches every kind of grass, `*soil*` soil block and its variants, `☆*` every miracle and godly item.
- A checklist editor beside the raw list.

## Also
- Using the Instant Actions mod? Crowbar prying bypasses it, so chests actually open. On by default; lockpicks have the same option. Toggle either in the settings.
- Includes the [Auto-Explore Shearing Extension](https://steamcommunity.com/sharedfiles/filedetails/?id=3837309390); its own shearing turns off while that mod is enabled.

English, Japanese and Simplified Chinese. Translations: Claude (AI).

Disclosure: I used Codex and Claude (AI) as coding and translation assistants while building this mod. The Workshop preview image was drawn in code (`tools/make_preview.py`) with Claude's help. The design, testing and final decisions are my own.

MIT licensed. Contains no AutoExplore or Elin code or assets.
