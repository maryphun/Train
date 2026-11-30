# Momoka MainMenu Spine pilot

This pilot uses MainMenu's default jacket portrait, `Ch_Toka_Casual_default.png`, on a two-bone Spine 4.2 rig. Both attachments follow the same breathing motion so the face stays aligned. `idle` loops over four seconds and blinks once per loop. `smile` plays for one second. The default expression is baked into the original jacket portrait. The blink and smile use small replacement regions assembled from the game's matching faceless portrait and smile layer.

## Preview or edit in Spine

Use a licensed Spine 4.2 editor. Choose **Import Data**, select `MomokaMainMenu.json`, and set the Images path to the adjacent `images` directory if Spine doesn't resolve it automatically. Select `idle` or `smile` in Animate mode. Save the editable `.spine` project beside the JSON if you want to continue refining the rig in Spine.

## Bring it into Unity

Install the licensed [spine-unity 4.2 runtime](https://esotericsoftware.com/spine-unity-installation). The `Runtime` folder has the JSON, the `.atlas.txt`, and the single texture page together. Copy those three files into one Unity asset folder after the runtime is available. The atlas uses straight alpha. Use the runtime's straight-alpha Canvas material and preserve the atlas dimensions in the texture importer.

Place a `SkeletonGraphic` under **Canvas / Background / Character** in `MainMenu`. The skeleton origin matches the center of the current sprite rect. Its original art width is 1950 pixels and MainMenu displays the portrait in a roughly 1333-unit-wide rect. Match that framing using the skeleton import scale and the graphic's transform. Set `idle` as a looping starting animation. For a test, play `smile` once on the next animation track. Keep the existing `Image` and `Face` object as the fallback for other outfits. Before enabling the new graphic in the normal scene, switch between it and those sprite layers based on whether the saved outfit is `Ch_Toka_Casual_default`.

Run `PrepareTextures.ps1` to regenerate the loose PNGs and the runtime atlas from the original artwork. The generated face regions and atlas are stored outside Unity's `Assets` folder until the licensed runtime is installed. The source artwork is read-only during generation.
