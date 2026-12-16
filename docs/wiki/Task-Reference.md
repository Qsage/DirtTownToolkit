# Task reference

The [Mission Editor](Mission-Editor.md) registers 23 task kinds. The table shows the starting names and TOML fields used by the editor. Verify each objective in the target game build.

- **Rectangle** uses the center `x`, `z`, dimensions `sx`, `sz` and rotation `yaw_deg`.
- **Circle** uses `x`, `z` and `radius`.
- **Global** has no viewport shape.

| Kind | Default task name | Geometry | Registered specific fields |
| --- | --- | --- | --- |
| `level` | pad | Rectangle | `height`, `tolerance`, `share` |
| `reach` | goal | Circle | `machine` |
| `fill` | bay | Rectangle | `material`, `tonnes` |
| `find` | loader | Global | `machine` |
| `rock` | boulder | Rectangle | `half_min`, `count` |
| `clear` | lot | Rectangle | `stones`, `half_min` |
| `stones` | yard | Rectangle | `half_min` |
| `strip` | lot | Rectangle | `material`, `tolerance`, `share` |
| `island` | island | Circle | `depth` |
| `sold` | gravel | Global | `material`, `tonnes` |
| `crush` | gravel | Global | `material`, `tonnes` |
| `blast` | rock | Global | `material`, `count` |
| `track` | track | Global | `length` |
| `laps` | laps | Global | `length`, `count` |
| `drop` | cliff drop | Global | `height` |
| `todo` | job | Global | None registered |
| `pile` | pile of gravel | Rectangle | `material`, `height`, `to`, `step`, `share`, `spoiled` |
| `blown` | pillar | Rectangle | `material`, `height`, `share` |
| `gap` | gap | Rectangle | `machine` |
| `drain` | swamp | Rectangle | `depth`, `share` |
| `rescue` | area | Rectangle | `machine` |
| `cover` | beach | Rectangle | `material`, `depth`, `share` |
| `scrub` | track | Rectangle | `share` |

## Common fields

| Field | Use |
| --- | --- |
| `name` | Short task name |
| `sheet` | Progress text, for example `Progress text: {}` |
| `bill` | Completion message |
| `pay` | Reward |
| `material` | Material ID from the target site |
| `share`, `spoiled` | Percentage in the editor, fraction in TOML |

## Example of a level task

Place a 4 × 4 m pad with its center at X = 64 m, Z = 64 m. For a target elevation of 5 m, enter 5 for height and 0.15 for tolerance. Set share to 95 percent. Check that the target is reachable at the chosen location and that the pad fits within the map.
