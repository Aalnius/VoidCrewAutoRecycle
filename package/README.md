# Auto Recycle Tiers

Extends the fabricator's auto-recycle. Once the fabricator has the auto-recycle upgrade (fabricator level 2), every item you have ticked is recycled as soon as it is put in.

## The Auto Recycle tab

Once the fabricator has the auto-recycle upgrade (fabricator level 2), an **Auto Recycle** tab appears. Tick the items you want recycled. Items that come in three ranks (Mk I-III, or Small/Medium/Large) have a single entry, and the Rank 1/2/3 boxes choose which ranks are recycled. Weapons such as the Benediction Cannon are listed by name. **Select all** and **Unselect all** change the items only. **Recycle blank crates** is a separate box.

Changes on the tab last for the current run only.

## Your defaults

Open Void Manager (F5), pick **Auto Recycle Tiers**, then **Auto recycle defaults**. Whatever you set there is what each run starts with (blank crates are off unless you turn them on). The defaults are saved in `BepInEx/config/voidcrew.autorecycletiers.cfg`, which you can also edit directly. They can only be changed there, not from the fabricator.

Items you fabricate are never recycled automatically. Take one out and put it back in and it will be.
