# Palladian Grammar — Grasshopper C# Scripts

Grasshopper C# Script components for **Rhino 8** that implement the first three stages of
Stiny & Mitchell's *Palladian Grammar* (1978), a shape grammar that generates the ground
plans of Palladian villas. Each script is one stage of the derivation.

**Units:** 1 unit = one Vicentine foot. The standard wall thickness is **2**.

---

## Pipeline

The stages are chained. Each one passes a text **state** (a serialized `PGState`: the
grid's column widths, row depths, wall thickness, spaces, current stage and label) to the
next stage through its `Grid` output:

```
 Stage 1: Grid              Stage 2: Exterior wall        Stage 3: Room layout
 (rules 1–10)               (rule 11)                     (rules 12–19)
 ┌──────────────┐  Grid →   ┌──────────────┐   Grid →     ┌──────────────┐   Grid →  (Stage 4,
 │ CentreWidth  │  State    │ State        │   State      │ State        │            not yet
 │ SideWidths   │──────────▶│              │─────────────▶│ Choices      │──────────▶ written)
 │ RowDepths    │           │              │              │ Random, Seed │
 │ Wall         │           │              │              │              │
 └──────────────┘           └──────────────┘              └──────────────┘
```

The other outputs (curves, Breps, labels, logs) are for display and baking in Rhino.

---

## Stage 1: Grid definition (rules 1–10)

**File:** `Stage_1_Grid-261203_e091f.cs`

Generates a bilaterally symmetric **(2m+1) × n "tartan" grid** of rectangles, separated
by one wall thickness and rooted at the origin. The north–south axis bisects the central
column.

| Rule | Effect |
|---|---|
| R1 | Initial rectangle at the origin |
| R3, R5 | Add symmetric column pairs (R2 / R4 stop east–west growth) |
| R7, R8–R10 | Add a row on the axis, then complete it across the columns |
| R6 | Stop north–south growth |

| Input | Type / access | Meaning |
|---|---|---|
| `CentreWidth` | double, item | Width of the central column (default 16) |
| `SideWidths` | double, list | Side column widths, from the axis outward; mirrored to the west |
| `RowDepths` | double, list | Row depths, south to north (default one row of 16) |
| `Wall` | double, item | Wall thickness (default 2) |

| Output | Meaning |
|---|---|
| `Grid` | Text state → Stage 2 `State` |
| `Cells` | Grid rectangles, row by row (south row first, west to east) |

---

## Stage 2: Exterior-wall definition (rule 11)

**File:** `Stage_2_Ext_Wall-261203_82dca.cs`

Draws a rectangle one wall thickness outside the grid to form the exterior wall. The wall
pattern is that rectangle minus the grid spaces. It also adds the labels **P** (corners)
and **B** (north/south). Label **B** is what allows the Stage 3 rules to start.

| Input | Type / access | Meaning |
|---|---|---|
| `State` | string, item | The `Grid` output of Stage 1 |

| Output | Meaning |
|---|---|
| `Grid` | Text state → Stage 3 `State` |
| `Outer` | Outer face of the exterior wall |

---

## Stage 3: Room layout (rules 12–19)

**File:** `Stage_3_Rooms-261203_e1e63.cs`

Joins spaces of the wall pattern, step by step, into rectangular, I-, T- or +-shaped
rooms. **At most one room is non-rectangular**, and that room is bisected by the
north–south axis. The stage needs a Stage 2 state with label **B**, and ends when the
label becomes **C**.

| Rule | Effect |
|---|---|
| R12 | Merge a west space, the axis space and its east mirror into one rectangle |
| R13 | Merge an east–west pair of spaces (and their mirror) |
| R14 | Merge two stacked axis spaces of equal width |
| R15 | Merge a north–south pair of spaces (and their mirror) |
| R16 | I-shaped room on the axis: wide / narrow / wide (B → C) |
| R17 | T-shaped room on the axis: wide over narrow, or inverted (B → C) |
| R18 | +-shaped room on the axis: narrow / wide / narrow (B → C) |
| R19 | Finish with rectangular rooms only (B → C) |

### How to drive it

- **By hand:** the `Options` output lists every rule application possible on the current
  shape, numbered `[0]`, `[1]`, … Add the number you want to the `Choices` list, and the
  next set of options appears. Each entry in `Choices` is one derivation step. An
  out-of-range choice stops the derivation and logs a warning. Choices after the stage
  finishes are ignored.
- **Randomly:** set `Random = true` and pick a `Seed`. Merges are weighted 1.0 and
  non-rectangular rooms 0.6. Finishing (R19) gets likelier with each step, so the plan
  ends up with a Palladian number of rooms.

| Input | Type / access | Meaning |
|---|---|---|
| `State` | string, item | The `Grid` output of Stage 2 |
| `Choices` | int, list | One option index per derivation step |
| `Random` | bool, item | Derive randomly instead of using `Choices` |
| `Seed` | int, item | Random seed |

| Output | Meaning |
|---|---|
| `Grid` | Text state (for a future Stage 4) |
| `Rooms` | Room outlines (closed curves) |
| `Walls` | Wall pattern as a planar Brep; hatch this |
| `Outer` | Outer face of the exterior wall |
| `Axis` | North–south axis line |
| `Options` | Rule applications available now (`[index] rule  where`) |
| `LabelPts` / `LabelTxt` | Labels P and B (or C once the stage is finished) |
| `Log` | The derivation, step by step, plus a room summary |

---

## Setting up a component in Grasshopper

Rhino 8 builds the `RunScript` signature from the component's parameters. To use a script:

1. Place a **C# Script** component on the canvas.
2. Create the inputs and outputs listed in the script's header comment. Right-click each
   input to set its **type hint** and **item/list access** as shown in the tables above.
3. Paste the contents of the `.cs` file into the component.
4. Wire the stages together: `Grid` → `State`.

The simplest option is to copy the ready-made components from the Grasshopper definition.

---

## Files in this folder

| File | Purpose |
|---|---|
| `Stage_1_Grid-*.cs`, `Stage_2_Ext_Wall-*.cs`, `Stage_3_Rooms-*.cs` | The three script components |
| `GrasshopperScripts.csproj` | .NET 7 project that references Rhino 8's `RhinoCommon`, `Grasshopper` and `GH_IO` DLLs, so VS Code gives IntelliSense for the scripts |
| `.editorconfig` | 4-space indentation for `.cs` files |
| `.vscode/settings.json` | Points the editor at Rhino 8's Python stubs and interpreter |
| `bin/`, `obj/` | Build output from the project file (safe to ignore) |

Each script defines its own copy of the `PGState` class, so every component works on its
own without shared code.

---

## Reference

Stiny, G. & Mitchell, W. J. (1978). *The Palladian grammar.* Environment and Planning B,
5(1), 5–18.
