# Chamber blocks

A chamber is a melee attack started just before an incoming hit lands, in the mirrored direction, that stops the hit without a block.

cRPG decides chambers itself, on the server. Those of the engine are turned off, because their window depends on an animation and is not compensated for the ping.

## cRPG chambers

`CrpgChamberBehaviorServer` records when each agent starts and releases an attack. When a melee swing is about to hit an agent, a Harmony patch on `Mission.MeleeHitCallback` asks it whether the hit is chambered. If it is, the hit does no damage and the attacker's weapon bounces.

### Rules

All of these must be true:

1. The swing would have hit the defender's body. Kicks, bashes, couched and braced weapons, crush-throughs and teammates are excluded.
2. The defender is readying an attack, or has just released it.
3. The directions match:

   | Incoming attack | Defender's attack |
   |---|---|
   | Up | Up |
   | Thrust (`AttackDown`) | Thrust or up |
   | Left | Right |
   | Right | Left |

4. The defender has a weapon, or the attacker has none either.
5. The defender looks towards the attacker.
6. The defender's attack started within the window before the hit, as they saw it on their screen: `time between both on the server + min(ping, maximum compensated)`.

An attack that starts on the server after the hit cannot chamber, whatever the ping.

### Settings

They are hot constants: a moderator or an admin changes them in the chat, and they apply to the next hit. They go back to their default when the server restarts.

- `constl chamber` lists them.
- `const <id> <value>` changes one.
- `constr <id>` resets one, `constr` resets all.

| Id | Default | Setting |
|---|---|---|
| 1 | 1 | Chambers on (1) or off (0). The native ones stay off. |
| 2 | 150 | Latest start of the attack, in ms before the hit |
| 3 | 250 | Earliest start of the attack, in ms before the hit |
| 4 | 100 | Maximum ping compensated, in ms |
| 5 | 90 | Maximum angle to the attacker, in degrees on each side |
| 6 | 1 | Also count attacks already released (1) |
| 7 | 0 | Only count attacks started after the attacker released theirs (1) |
| 8 | 0.25 | Stun added to the attacker, in seconds |
| 9 | 0.4 | Distance between the body and the sparks, in meters |
| 10 | 1 | Write the attempts to a file (1) |
| 11 | 0 | Tell the attempts to both players in the chat (1) |

- The window has the same width at any ping only if its latest start (2) is at least the maximum ping compensated (4).
- Setting 8 is added to a base stun of 0.1 s for a swing and 0.67 s for a thrust. The total stays between `stun_period_bounce` (0.338 s) and `StunPeriodMax` (0.8 s), like for a native chamber. So below 0.24 it changes nothing for a swing, and above 0.13 it changes nothing for a thrust.

### Bots

Bots chamber with the same rules, with no ping to compensate. They try on purpose when the swing of their enemy is between 10 and 40 % of its release, with a chance of at most about 4 % per decision (half of `AiTryChamberAttackOnDecide`). The engine doesn't look at the chamber window for this (`Agent_ai::try_chamber_attack`).

### Log

Each hit received within a second of starting an attack is written to `Modules/cRPGLogs/chambers_[instance]_[date].tsv`, with its timings and the reason why it was chambered or not. `reaction_ms` is negative when the defender started before the attacker released their swing: a chamber with a negative value may be two attacks that crossed by luck.

## Native chambers

This is how Bannerlord v1.5.7 decides one.

The decision is native code. It was read from the Linux dedicated server's `bin/Linux64_Shipping_Server/libGame.so`, which still has its symbols. Function names below are the real ones. C# only receives the result, `CombatCollisionResult.ChamberBlocked`.

### Conditions

`Mission::check_parry` returns `ChamberBlocked` when all of these are true at the server tick where the attacker's swing reaches the defender:

1. The defender's upper body action (channel 1) has the type `ReadyMelee`. Holding or releasing a swing does not count.
2. That action is the `ready_action` of the weapon usage in `item_usage_sets.xml`. The `ready_from_up_action`, `ready_from_left_action` and `ready_from_right_action` variants do not count, so an attack that starts with one of them can never chamber.
3. The directions match, as in the table above, except that a thrust only chambers with a thrust.
4. The blend weight of the ready animation is in `[minimum_anim_strength_for_chamber_block, maximum_anim_strength_for_chamber_block)`.
5. The swing touches the defend capsule (see [Geometry](#geometry)).

There is no facing check on this path, unlike for a block.

If a condition is not met, the engine tries again on every tick while the swing is still in the capsule, until it reaches the body.

### Timing window

"Anim strength" is how far the ready animation has faded in over the previous pose, from 0 to 1. It is not the progress of the attack. The window opens shortly after the ready starts and closes when the fade ends, even if the player keeps holding the attack.

The weight follows `6x⁵ - 15x⁴ + 10x³`, where `x` is the elapsed part of the fade. The default weights, 0.15 to 0.85, are 42 % of the fade (0.29 to 0.71).

The length of the fade is computed when the ready starts (`Agent_combat_state::start_attack_ready_action`). It is not the blend-in period of the animation clip:

```
speed = handling / 100 * HandlingMultiplier * SwingSpeedMultiplier   (ThrustOrRangedReadySpeedMultiplier for a thrust)
fade  = max(2 * sqrt(distance / (38 * ready_speed_multiplier * speed)),
            2 * sqrt(angle    / (70 * ready_speed_multiplier * speed)),
            0.29 s)
```

`distance` (m) and `angle` (rad) are how far the weapon travels from its current pose to the ready pose. 38, 70 and 0.29 are hardcoded.

At the 0.29 s minimum, which most weapons reach unless they are slow or travel far, the window is 122 ms: 84 to 206 ms after the ready starts on the server. Weights of 0.01 to 0.99 make it 229 ms, which is about the most these parameters allow.

Better handling, more weapon master or a higher `ready_speed_multiplier` shorten the window until the fade reaches 0.29 s, and have no effect on it after that.

### Latency

The server decides alone, with its own clock.

- **Blocks are compensated.** When the swing reaches the body, `Agent::is_blocking` counts the block as `min(133 ms, client lag)` older than it is.
- **Chambers are not.** Nothing on the chamber path reads the client lag.

The defender sees the swing late and their input arrives late, so they have to press about one round trip earlier than what they see on screen. The window does not shrink, but it moves with the ping, and it is a different timing for each player and each server.

### Geometry

Before testing the body, `Mission::check_attack_clsn` tests the swing against a capsule that starts at the defender's upper body and extends forward by the length of their weapon. Weapon blocks and chambers share it.

- It has no setting of its own. Its radius is `collision_radius` from the combat parameters of the attacker's animation (0.05 m if not set), so raising it widens every hit.
- If the swing misses the capsule but touches the body, a block gets a second test and a chamber does not. A swing coming from the side or from very close can therefore be blocked but not chambered.

### After a chamber

`MissionCombatMechanicsHelper.GetDefendCollisionResults` applies the result:

- The attacker's stun grows by up to 0.25 s, against 0.15 s for a perfectly timed block (`Parried`).
- The defender is not stunned. C# computes a stun with `StunDefendWeaponWeightBonusChamberBlocked`, but `Agent_combat_system::choose_and_play_defend_action` only applies it to blocks, so that parameter has no effect.
- A chamber cannot be crushed through.

### What can be changed

| Setting | File | Effect |
|---|---|---|
| `minimum_anim_strength_for_chamber_block` | `native_parameters.xml` | Start of the window. |
| `maximum_anim_strength_for_chamber_block` | `native_parameters.xml` | End of the window. Above 1, any held attack chambers. |
| `ready_speed_multiplier` | `native_parameters.xml` | Lower means a longer fade and window, but slower attacks for everyone. |
| `ready_from_*_action` | `item_usage_sets.xml` | Without them, the attack uses `ready_action`, which can chamber. |

Setting both anim strengths above 1 turns native chambers off, because the weight never exceeds 1. This is what cRPG does.

`Agent.GetActionChannelCurrentActionWeight(1)` returns the same weight in C#.

`Mission.GetDefendCollisionResults` is called for every chamber before it is final. If it sets `crushedThrough`, the chamber is dropped and the swing goes on as a crush-through: it loses momentum, plays the crush sound, and that defender can no longer block or chamber the same swing.

### Not confirmed

- When the engine picks a `ready_from_*` action. `Agent_combat_state::has_quick_ready_chance` suggests it is when a player chains a swing in another direction during the release of the previous one.
- The window of Warband. No measured value was found.
- The native behavior was read from the code and has not been measured in game.
