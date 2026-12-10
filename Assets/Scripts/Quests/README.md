# Quest system

`QuestRuntimeBootstrap` starts the persistent quest service and journal automatically when a scene loads. The first run seeds five example main, side, and bounty quests. Open the journal with **J** and close it with **Esc**. The tracked quest HUD stays in the upper right; its header collapses it, and the journal icon in the lower left opens the full journal.

## Connect game interactions

- Add `QuestOffer` to an NPC or notice board, set its `questId`, then call `Offer()` from the existing interaction UnityEvent. It accepts and tracks the quest and displays an acceptance banner.
- Add `QuestObjectiveTrigger` to an object and set `questId` and the exact objective description. Call `Activate()` when the pickup is collected, enemy is defeated, or interaction completes. For a scene trigger collider instead, enable `activateOnPlayerEntry` and make sure the player has a `SimplePlayerController` on its root or parent.
- For code driven progress, call `QuestSystem.Instance.AddProgress(questId, objectiveIndex, amount)` or `AddProgress(questId, objectiveDescription, amount)`. Use `AddProgressOnce` with a stable source ID when loading the same event again must not count it twice.

The journal filters active, available, and completed quests and each quest kind. It supports accepting, tracking, confirmed abandoning, completion, and one-time claiming. Gold, experience, item counts, objective progress, accepted quests, tracked quest, and claimed rewards are saved in `PlayerPrefs`. Read totals through `Gold`, `Experience`, and `GetItemCount(itemName)`; connect those values to the game's economy and inventory when those systems are present.

Quest progress is deliberately event driven. The sample quests appear in the journal at first launch; wire their objectives to actual world interactions with the components or API above. The included Demo scene has no matching quest NPC or objective triggers preconfigured.
