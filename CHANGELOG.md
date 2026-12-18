# Changelog

## 1.4.3

AutoExplore Extended 1.4.3
- The pickup list's checklist no longer offers two unfinished vanilla signs ("(planned) training/prayer spot sign").
- Fixed: in the list editor, a * pattern no longer appears among the items it covers.
- Updated Workshop screenshots.

日本語
- 拾う除外リストのチェックリストに、未完成のバニラの看板2種（「(planned) training/prayer spot sign」）が出なくなりました。
- 修正：リスト編集で、* パターン自体がそのパターンに含まれるアイテムとして表示されなくなりました。
- ワークショップのスクリーンショットを更新しました。

简体中文
- 拾取排除列表的清单不再列出两个未完成的原版告示牌（“(planned) training/prayer spot sign”）。
- 修复：在列表编辑器中，* 模式本身不再显示在其覆盖的物品中。
- 更新了创意工坊截图。


## 1.4.2

AutoExplore Extended 1.4.2
- AutoExplore 1.7.1's new combat stop settings (Combat tab): Japanese and Chinese text, and the MP checkbox now reads "Combat stop counts MP if you have Mana Body".

日本語
- AutoExplore 1.7.1の新しい戦闘停止の設定（戦闘タブ）を日本語化し、MPのチェックボックスを「マナの体があれば、戦闘停止にMPも含める」としました。

简体中文
- 为AutoExplore 1.7.1新增的战斗停止设置（战斗标签页）添加了中文，MP复选框改为“若有玛那身躯，战斗停止时也计算MP”。


## 1.4.1

AutoExplore Extended 1.4.1
- Fixed: blast mining stopped to swap flam stacks whenever the pack was full. A full pack is fine (the held stack keeps its slot); it now only stops when the pack is overflowing, when the game itself would drop the held stack.
- New setting, flam hardness choice: take up the softest flam that breaks the walls there before each throw (default; saves hard flam for ore), or keep the one in hand while it works (fewer swaps).

日本語
- 修正：荷物がいっぱいだと、爆破採掘がフラムの束を持ち替えられずに止まっていました。いっぱいでも問題ありません（持っている束は枠を保ちます）。荷物があふれていて、ゲーム自体が持っている束を落とす場合のみ止まります。
- 新しい設定「フラムの硬さの選び方」：投げる前に、そこの壁を壊せる最も柔らかいフラムに持ち替える（初期設定。硬いフラムを鉱脈用に残す）か、壊せる間は手に持っているものを使う（持ち替えが少ない）。

简体中文
- 修复：背包满时，爆破采矿会因无法更换弗拉姆而停止。背包满并没有问题（手中的那组保留其格子）；现在只有在背包溢出、游戏本身会丢下手中物品时才会停止。
- 新设置“弗拉姆硬度选择”：每次投掷前换用能炸开该处墙壁的最软的弗拉姆（默认；把硬的留给矿脉），或在能炸开时继续用手中的（更少更换）。


## 1.4.0

AutoExplore Extended 1.4.0
- Blast mining: hold flam or mega flam in Mining or Combined mode and AutoExplore blasts walls from a safe distance instead of digging them. Before each throw it takes up the softest stack that can break the walls there (ore veins included); when the held stack runs out it takes up the next, like lockpicks.
- Setting: use only the kind in hand (default) or both flam and mega flam.
- It stops with a message when no flam left can break the walls, or when your pack is too full to swap stacks. Never in towns or on your own land; it waits for allies and neutrals to leave the blast.
- Sleep when sleepy (on by default): once you are Sleepy, AutoExplore stops to sleep through its own rest, on your bed if you carry one.

日本語
- 爆破採掘：採掘モードか複合モードでフラムかメガフラムを持つと、壁を掘る代わりに安全な距離から爆破します。投げる前に、そこの壁（鉱脈を含む）を壊せる最も柔らかい束に持ち替え、手持ちがなくなると次の束を持ちます（ロックピックと同様）。
- 設定：手に持っている種類のみ（初期設定）か、フラムとメガフラムの両方。
- 壁を壊せるフラムがなくなったとき、または荷物がいっぱいで持ち替えられないときはメッセージを出して止まります。町や自分の土地では行いません。味方や中立が爆破範囲から出るまで待ちます。
- 眠くなったら眠る（初期設定でオン）：眠気が出ると、AutoExplore自身の休憩で眠ります（ベッドを持っていればベッドで）。

简体中文
- 爆破采矿：在采矿或综合模式下手持弗拉姆或超级弗拉姆时，从安全距离爆破墙壁，而不是挖掘。每次投掷前会换用能炸开该处墙壁（包括矿脉）的最软的一组；手中的用完后会拿起下一组（与开锁器相同）。
- 设置：仅限手中的种类（默认），或弗拉姆和超级弗拉姆都用。
- 没有能炸开墙壁的弗拉姆时，或背包太满无法更换时，会提示并停止。不会在城镇或自己的土地上进行；会等待同伴和中立角色离开爆破范围。
- 困了就睡觉（默认开启）：变得困倦时，AutoExplore会通过自身的休息来睡觉（带着床时睡在床上）。


## 1.3.2

AutoExplore Extended 1.3.2
- List editors show the items each * pattern covers, under the text box, grouped by pattern (scrolls when long).
- Wildcard examples that fit each list: *grass* for gathering, *soil* for mining and the home whitelist, *garbage* for the pickup filter.

日本語
- リスト編集で、各 * パターンに含まれるアイテムをテキスト欄の下にパターンごとに表示します（長い場合はスクロール）。
- ワイルドカードの例を各リストに合うものにしました：採取は *grass*、採掘と拠点のホワイトリストは *soil*、拾う絞り込みは *garbage*。

简体中文
- 列表编辑器在文本框下方按模式分组显示每个 * 模式覆盖的物品（内容较长时可滚动）。
- 通配符示例改为适合各列表的内容：采集用 *grass*，采矿和基地白名单用 *soil*，拾取筛选用 *garbage*。


## 1.3.1

AutoExplore Extended 1.3.1
- Fixed: typing in a list editor could also tick items in the checklist beside it (letter keys acted as list shortcuts), adding unwanted names to the list.
- The pickup list's checklist now offers plain item names instead of stack names from the map ("10 burnable garbages").
- List checklists highlight names a * pattern covers, with the pattern shown after the name (e.g. acid trap (ac*)).

日本語
- 修正：リスト編集で文字を入力すると、横のチェックリストの項目にもチェックが入り（文字キーがリストのショートカットとして働き）、不要な名前が追加されることがありました。
- 拾う除外リストのチェックリストは、マップ上の束の名前（「10 burnable garbages」）ではなく、アイテムの名前を表示します。
- チェックリストで * パターンに含まれる名前を色付きで表示し、名前の後ろにそのパターンを示します（例：acid trap (ac*)）。

简体中文
- 修复：在列表编辑器中输入时，旁边清单中的项目也可能被勾选（字母键被当作列表快捷键），导致添加了不需要的名称。
- 拾取排除列表的清单现在显示物品名称，而不是地图上的堆叠名称（“10 burnable garbages”）。
- 清单会高亮被 * 模式覆盖的名称，并在名称后显示该模式（例如 acid trap (ac*)）。


## 1.3.0

AutoExplore Extended 1.3.0
- Wildcards: the list editor now accepts AutoExplore's new * wildcards (e.g. *hammer*, ☆*), which it used to refuse to save. They also work in the home whitelist and the pickup filter.
- New pickup filter (Filters tab): leave heavy loot behind, or pick up only the items you list.

日本語
- ワイルドカード：リスト編集でAutoExploreの新しい * ワイルドカード（例：*hammer*、☆*）を保存できるようになりました（以前は保存できませんでした）。拠点のホワイトリストと拾う絞り込みでも使えます。
- 拾うアイテムの絞り込みを追加（フィルタータブ）：重い戦利品を置いていくか、リストのものだけ拾います。

简体中文
- 通配符：列表编辑器现在可以保存AutoExplore新增的 * 通配符（例如 *hammer*、☆*），以前无法保存。基地白名单和拾取筛选中也可使用。
- 新增拾取筛选（过滤标签页）：留下沉重的战利品，或只拾取列表中的物品。


## 1.2.4

AutoExplore Extended 1.2.4
The license file in the Workshop download is now LICENSE.txt, so it opens directly on Windows. No gameplay changes.

日本語
ワークショップ版のライセンスファイルをLICENSE.txtにしました(Windowsでそのまま開けます)。ゲーム内容に変更はありません。

简体中文
创意工坊版本的许可证文件改为LICENSE.txt，可在Windows上直接打开。游戏内容无变化。


## 1.2.3

AutoExplore Extended 1.2.3
The Workshop download now includes the MIT license file. No gameplay changes.

日本語
ワークショップ版にMITライセンスファイルを同梱しました。ゲーム内容に変更はありません。

简体中文
创意工坊版本现已附带MIT许可证文件。游戏内容无变化。


## 1.2.2

AutoExplore Extended 1.2.2
Added System menu > Mod > Bug reports > AutoExplore Extended: a window that copies a bug report (versions, enabled mods, log) to post at https://github.com/gharkz/elin-mods-support/issues

日本語
システムメニュー > Mod > Bug reports > AutoExplore Extended を追加。不具合報告(バージョン、有効なMod、ログ)をコピーして https://github.com/gharkz/elin-mods-support/issues に投稿できます。

简体中文
新增 系统菜单 > Mod > Bug reports > AutoExplore Extended:可复制问题报告(版本、已启用模组、日志)并发布到 https://github.com/gharkz/elin-mods-support/issues 。


## 1.2.1
- Own land: natural things too (optional, General tab): at home, harvest wild plants, stones, trees and rocks even on
  tiles you've changed; crops on farm fields stay protected. Chests and storage are never touched.
- Home walls & floors whitelist (with an on/off checkbox): walls and floors at home are only mined or dug when named on
  it. Named lists, each base remembers its own; suggestions from the current map first (water left out).
- Duplicate button on every list window (restriction lists, material lists, multi-tool presets): copies are named
  name_2, name_3, ...
- Fix: pressing AutoExplore's mode key on the title screen no longer throws an error.

## 1.2.0
- Lawnmower path (multi-tool, on by default): explores and works the map in back-and-forth lanes as wide as your
  sight, chunk by chunk, then nearest-first for stragglers. Covers the playable area only.
- Lawnmower path for AutoExplore's own modes (experimental, off by default).
- Fight in place (optional): never chase enemies; fight with what's in reach, then resume the route or the job.
- Tool in Hand: the held tool also does its usual jobs on top of the preset.
- Pickaxe & Axe Work: objects (trees, rocks), walls, or both; tool choice follows the game's own harvest rules.
- Only seen tiles are worked; seen animals within a few tiles are sheared first.
- Fixes: interrupted jobs retry instead of stalling the run; no more "nothing to do" with work left.

## 1.1.1
The starter all_tools preset starts out of the cycle: multi-tool mode never appears until you turn a preset on.

## 1.1.0
Multi-tool mode: named presets of tools; one pass over the map, swapping to the best carried tool for each job.
Sickle first on reapable plants; lockpick before crowbar. Presets join AutoExplore's mode key after Combined or use
their own key; reorder with arrows. New Multi-tool settings tab.

## 1.0.4
New setting, on by default: shovel mode skips platforms and bridges (and the floor beneath them).
Digging a raised platform out from under you can leave you stuck.

## 1.0.3
Key settings now ask you to press a key, like the game's own key binding (Esc cancels, Del clears),
instead of opening a list of every key.

## 1.0.2
Settings say "locked containers" instead of "locked chests" (clam shells and the like count too);
practice chests keep their name. Tool labels read "when shovel/shears tool selected". No behaviour change.

## 1.0.1
Internal rename: the DLL, namespace and mod ID now say AutoExploreExtended (they still said
Lockpicking from development). Your settings and lists are carried over automatically.

## 1.0.0
First public release: crowbar/lockpick chests, shearing, shovel floors and tracks, tracks while
mining, the settings window, named restriction lists, material filters, Instant Actions
compatibility, and English/Japanese/Simplified Chinese UI.
