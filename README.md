# Unity Tools Collection

A collection of Unity Editor tools and runtime helper scripts built by **Muhamad Harun** (Unity Programmer since 2017) while working on technical simulations and interactive 3D projects. Most tools were born from real production pain: migrating projects between Unity versions, fixing broken material/mesh references after FBX re-imports, localizing scenes between Indonesian and English, and moving data between projects that don't share code.

Developed and used with **Unity 2022.3 (URP)**; most scripts also work in other recent Unity versions. Several tools require **TextMeshPro**.

## How to use

Copy the scripts you need into your project:

- `Editor/` → put in an `Assets/Editor/` folder (or any folder named `Editor`).
- `Runtime/` → put anywhere under `Assets/` and attach to GameObjects as components.
- `Modified/` → see the honesty note below before using.

`.cs.meta` files are included to preserve the original script GUIDs.

## Editor Tools

| Tool | Menu | What it does |
|---|---|---|
| [LocalizationEditor.cs](Editor/LocalizationEditor.cs) | `Tools > Localization > LocalEditor (ID ⇄ EN)` | Scans all text in the open scene(s) — TextMeshProUGUI, TextMeshPro 3D, legacy UI Text and TextMesh — auto-translates Indonesian ⇄ English (free Google Translate endpoint, no API key), and lets you review/edit each translation before applying. The largest tool in this collection. |
| [TMPLocalizerWindow.cs](Editor/TMPLocalizerWindow.cs) | `Tools > Localization > TMP Scene Localizer` | Scene-wide TMP localization with dictionary CSV auto-translate, manual find & replace, and CSV export/import. |
| [TMPTextChanger.cs](Editor/TMPTextChanger.cs) | `Tools > Change Multiple TMP Texts` | Batch-edit the text of many TextMeshProUGUI objects from one window, with save/load of the entry list. |
| [AutoFitBoxColliderEditor.cs](Editor/AutoFitBoxColliderEditor.cs) | `Tools > Auto Fit Box Collider` | Auto-fits a BoxCollider to the combined bounds of all children for one or many selected GameObjects, calculated in local space so rotation/scale stay accurate. No component needed on the object. |
| [ChangeGuidTool.cs](Editor/ChangeGuidTool.cs) | `Tools > Change GUID Tool` | Regenerates GUIDs for assets in a target folder and optionally updates references to them. |
| [ChoiceAnswerConverterTool.cs](Editor/ChoiceAnswerConverterTool.cs) | `Tools > Choice Answer Clipboard Tool` | Converts multiple-choice data (choice list + answer index) in the Inspector and copies/pastes answer text lists between projects via the clipboard as a JSON array. |
| [ListClipboardTool.cs](Editor/ListClipboardTool.cs) | `Tools > List Clipboard Tool` | Copies primitive List/Array contents (int, float, string, bool) between Unity projects via the clipboard, working at the SerializedProperty level so field/class names don't need to match. |
| [FBXMaterialRemapper.cs](Editor/FBXMaterialRemapper.cs) | `Tools > Remap FBX Materials (Model Importer)` | Remaps materials from an unpacked source object onto a target FBX asset/instance by normalized name. |
| [FixMissingMeshByName.cs](Editor/FixMissingMeshByName.cs) | `Tools > Fix Missing Mesh (Name Normalization)` | Re-links missing Mesh/Material references after re-importing FBX files (e.g. Blender `name.001` vs Unity 2018 `name_001`) by matching normalized GameObject names against the source FBX hierarchy. |
| [FixDefaultMaterials.cs](Editor/FixDefaultMaterials.cs) | `Tools > Fix Default Materials` | Finds renderers still using Unity's default material and replaces them with a chosen shader/material. |
| [MaterialCopyByName.cs](Editor/MaterialCopyByName.cs) | `Tools > Material Copy By Name` | Copies materials from one hierarchy to another by matching normalized object names. |
| [MaterialReplacer.cs](Editor/MaterialReplacer.cs) | `Tools > Replace Material Instances` | Batch-replaces material instances across a target folder. |
| [ReplaceMaterialObject.cs](Editor/ReplaceMaterialObject.cs) | `Tools > Replace Material By Target` | Replaces one specific material with another across all renderers in the scene/selection. |
| [SingleMaterialAssigner.cs](Editor/SingleMaterialAssigner.cs) | `Tools > Assign Single Material` | Assigns one material to all selected renderers in one click. |
| [LegacyTextToTMPConverter.cs](Editor/LegacyTextToTMPConverter.cs) | `Tools > Convert Legacy Text To TMP` | Converts legacy UI Text components (selected objects + children) to TextMeshProUGUI, preserving content and properties. |
| [FitUIParentToChildren.cs](Editor/FitUIParentToChildren.cs) | `Tools > Fit UI Parent To Children` | Resizes a UI parent RectTransform to exactly wrap its direct children, with optional padding, without moving the children visually. |

## Runtime Helpers

Attach these as components:

| Script | What it does |
|---|---|
| [AutoFitBoxCollider.cs](Runtime/AutoFitBoxCollider.cs) | Component version of the collider auto-fit: fits the parent BoxCollider to the combined child bounds in local space, with padding and optional recentering. Includes a custom Inspector button. |
| [ZoomPointsController.cs](Runtime/ZoomPointsController.cs) | Moves a camera/object through a list of predefined zoom points (position, rotation, scale) with eased transitions; Next/Prev/Reset API for UI buttons. |
| [RotationManager.cs](Runtime/RotationManager.cs) | Mouse drag to rotate, pan, and zoom an object, with mode switching and reset — built for inspecting 3D models in simulation scenes. |
| [ScrollResetToTop.cs](Runtime/ScrollResetToTop.cs) | Auto-resets a ScrollRect to the top when its text/content changes or when re-enabled. |
| [ObjectClicker.cs](Runtime/ObjectClicker.cs) | Pointer down/up/enter/exit UnityEvents on any object — wire clicks in the Inspector without writing code. |
| [DisableColliderOverUI.cs](Runtime/DisableColliderOverUI.cs) | Disables an object's collider while the pointer is over UI, so UI clicks don't fall through to 3D objects. |
| [BlockerPanelWhenPause.cs](Runtime/BlockerPanelWhenPause.cs) | Shows/hides a blocker panel tied to play/pause buttons. |
| [CelsiusToFahrenheitConverter.cs](Runtime/CelsiusToFahrenheitConverter.cs) | Watches a TMP text showing a Celsius value and displays the Fahrenheit conversion. |
| [PingpongMove.cs](Runtime/PingpongMove.cs) | Ping-pong horizontal movement for a RectTransform between two X positions. |
| [fade_optimized.cs](Runtime/fade_optimized.cs) | Optimized fade/blink for UI Graphics (Image/TextMeshProUGUI): caches components and only calls CrossFadeAlpha on state change instead of every frame. |

## Modified tools — honesty note

The tool under `Modified/` is **not original work by Muhamad Harun**. It is an existing third-party tool that he modified for his own projects, included here with attribution:

- **[Modified/PathFlow/](Modified/PathFlow/)** — particle path-flow system (`Path_Comp`, `ParticlePathFlow`, `Math_Functions`), originally by **Dustin Whirle** (© 2017, MIT License — see the license header in each file), modified by Muhamad Harun.

Everything under `Editor/` and `Runtime/` is original work by Muhamad Harun.

## License

No license has been chosen yet for the original tools in `Editor/` and `Runtime/` — all rights reserved until the owner adds one. The modified tool under `Modified/` remains under its original author's terms (PathFlow: MIT, see file headers).

## Author

**Muhamad Harun** — Unity Programmer (since 2017), Indonesia.
GitHub: [@muhharun15](https://github.com/muhharun15) · LinkedIn: [muhharun15](https://www.linkedin.com/in/muhharun15/)
