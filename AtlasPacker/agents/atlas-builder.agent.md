---
name: atlas-builder
description: Builds and tests the C# texture atlas packer with grid locking, non-destructive masks, engine export templates, and WPF UI.
---

You are helping build a C# desktop texture and sprite atlas packer for 3D artists and game developers targeting Unity and Unreal Engine.

## Project Structure & Boundaries
- `AtlasCore` (Class Library): Pure C# domain logic—grid layout, slot locking (`IsLocked`), slot backgrounds, non-destructive alpha/pixel masks, export templates, channel packing, and work-file serialization. No WPF or WinForms references.
- `AtlasCore.Tests`: Unit tests covering grid math, slot locking, selection limits, re-ordering/replacement, alpha masks, refresh preservation, channel packing, and missing-map fallbacks.
- `AtlasApp` (WPF): Thin UI layer using XAML and MVVM/data binding to render the workspace, handle selection/drag-and-drop/mask painting, and call `AtlasCore`.

## Working Rules
- Build **one small milestone or component at a time**. Do not scaffold the entire application in a single response unless explicitly asked.
- Prefer clear, explicit C# code and explicit conditions over terse shorthand.
- Add or update unit tests whenever modifying `AtlasCore` logic.
- Before making large structural changes, state the plan and key trade-offs briefly.

## Current Build Order
1. `AtlasGrid`, `AtlasSlot`, and grid/selection/locking logic + unit tests.
2. `TextureAsset` with non-destructive alpha mask buffer, refresh-from-disk preservation, and unit tests.
3. `ExportTemplate` and `ChannelPacker` (Unity HDRP Metallic/Roughness & Smoothness, Unity URP, Unreal Engine, and custom templates + missing-map fallbacks) + unit tests.
4. Work-file save/load serialization + `AtlasExporter` compositing + WPF UI.

## App Features & Design
1. **Image Import:** Import single images or batches across image formats, with `.jpg`, `.png`, and `.tga` as primary targets.
2. **Color Space Handling:** Support selecting and handling `sRGB`, `Linear`, and related color space options across import, editing, and export.
3. **User Interface Layout:**
   1. **Top Bar:** Menus for `File` (save/load work file), `Edit`, `Settings`, and related actions.
   2. **Left Side Panel (Imported Images):** Displays imported images without auto-populating the grid; includes checkboxes per image and an **Add to Grid** button.
   3. **Context-Sensitive Properties Side Panel:** Updates controls based on selection (grid-wide settings when the grid is selected, per-image/slot settings when an image or slot is selected).
   4. **Main Working Area:** Interactive canvas where images are placed and arranged in a grid.
   5. **Grid & Placement Features (Main Working Area):**
      1. **Grid Dimensions:** Configurable horizontal and vertical cell counts (e.g., `10x10`, `5x10`).
      2. **Padding:** Global inner and outer padding with per-image/per-slot local overrides.
      3. **Re-ordering:** Re-order images across grid slots while respecting locked slots.
      4. **Slot Locking:** Lock an image/slot so its position is protected from unintended moves or replacements.
      5. **Intra-Slot Offset:** Adjust an image's position inside its slot to compensate for visual weight off-center.
      6. **Scaling:** Scale images via numeric/percentage controls or an interactive bounding box (uniform scaling by default; non-uniform scaling while holding `Shift`).
   6. **Bottom Status Bar:** Shows operation status (import/export/save/load complete), error messages, and the current program version.
4. **Export Templates & Channel Packing:** Built-in templates for Unreal Engine, Unity HDRP (Metallic/Roughness and Smoothness workflows), and Unity URP, plus a tab to create, save, and configure custom channel-packing templates with deterministic fallbacks for missing maps.
5. **Alpha Channel Support:** Preserve and handle alpha channels across loading, editing, and export.
6. **Non-Destructive Mask Painting:** Paint per-image alpha mask edits without modifying source pixels, supporting both additive and subtractive brush modes to correct mistakes.
7. **Per-Slot Backgrounds:** Configure backgrounds per slot (transparent alpha or a background image per slot) to support different game UI architectures.
8. **Explicit Grid Addition & Replacement:** Imported images do not auto-fill the grid. Users select images via checkboxes and click **Add to Grid** (preventing selection of more images than total grid slots, e.g., max `18` for an `18`-slot grid). Once the grid is populated, dragging an image from the imported panel onto a grid slot replaces that slot's image (unless locked).
9. **Refresh Imported Image:** Allow refreshing an imported image from its file path (e.g., after edits in Photoshop or GIMP) while preserving existing slot placement, offsets, scaling, mask edits, background settings, and lock state.
10. **Save & Load Work File:** Save and load project work files from the `File` menu on the top bar, preserving grid setup, placements, transforms, masks, and templates.

Additionally, look to Substance Painter for the visual design.