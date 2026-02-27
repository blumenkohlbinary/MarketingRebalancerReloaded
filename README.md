# Marketing Rebalancer Reloaded

A BepInEx mod for **Mad Games Tycoon 2** that lets you fully configure the marketing system — hype caps, campaign costs, hype per campaign, work points, overhype behavior, and the bombastic advertisement threshold.

Rewrite of [Marketing-Rebalancer](https://github.com/Aerin-the-Lion/MGT2mod.Marketing-Rebalancer) by **Aerin-the-Lion**, fixing all known bugs including the console marketing settings having no effect.

---

## What's Fixed vs. the Original

| Issue | Original | Reloaded |
|-------|----------|---------|
| Console marketing ignores all multiplier settings | ❌ Bug | ✅ Fixed |
| Console hype cap ignored (stays at 100) | ❌ Bug | ✅ Fixed |
| `new MonoBehaviour()` instantiated on every patch call | ❌ Bug | ✅ Removed |
| Modified arrays not restored when mod is disabled mid-session | ❌ Bug | ✅ Fixed |
| Hardcoded vanilla defaults (break on game updates) | ❌ Fragile | ✅ Read from game at runtime |
| Empty `SellGame` postfix patched for no reason | ❌ Dead code | ✅ Removed |
| Empty `Update()` method | ❌ Waste | ✅ Removed |
| `Debug.Log` instead of BepInEx logger | ❌ | ✅ Fixed |
| No `OnDestroy` / `UnpatchSelf` | ❌ | ✅ Added |
| Special marketing cases 0, 1, 3, 4 unnecessarily replaced | ❌ | ✅ Vanilla logic restored |
| Unused `___genres_` Harmony injection | ❌ | ✅ Removed |

---

## Installation

1. Install [BepInEx 5.4.x (Mono)](https://github.com/BepInEx/BepInEx/releases) for Mad Games Tycoon 2
2. **Remove** the original `Marketing-Rebalancer.dll` from `BepInEx/plugins/` if present
3. Copy `MarketingRebalancerReloaded.dll` into `BepInEx/plugins/MarketingRebalancerReloaded/`
4. Launch the game — config file is generated automatically

---

## Configuration

Config file: `BepInEx/config/aerin.Mad_Games_Tycoon_2.plugins.MarketingRebalancer.cfg`

> Config is **compatible with the original mod** — your existing settings are preserved on upgrade.

### 0. MOD Settings

| Key | Default | Description |
|-----|---------|-------------|
| Activate the MOD | `true` | Master on/off switch |

### 1. Basic Game Settings (applies to Game AND Console marketing)

Each of the 6 campaign tiers (Posters, Game magazines, Radio, Internet Ads, Top Streamer, TV) has 4 multipliers:

| Key | Default | Description |
|-----|---------|-------------|
| `{Tier} : Maximum Hype : (Number)x` | `1` | Max hype cap multiplier |
| `{Tier} : Hype Promotion : (Number)x` | `1` | Hype gained per campaign multiplier |
| `{Tier} : Work Points : (Number)x` | `1` | Work points required multiplier |
| `{Tier} : Price : (Number)x` | `1` | Campaign cost multiplier |

Example: setting TV Max Hype to `2` doubles the TV campaign's hype cap from 100 to 200.

### 2. Additional Game Settings

| Key | Default | Description |
|-----|---------|-------------|
| Maximum Hype Limit | `100` | Global hype ceiling for games and consoles |
| Border line of Bombastic advertisement | `100` | If hype is below this, the bombastic ads penalty is skipped |
| Customized Overhype | `100` | Overhype special marketing adds this amount instead of forcing hype to 200 |

---

## How It Works

### Patches (5 total)

| # | Target | Type | Purpose |
|---|--------|------|---------|
| 1 | `gameScript.AddHype` | Prefix | Enforces configurable hype cap for games |
| 2 | `platformScript.AddHype` | Prefix | Enforces configurable hype cap for consoles *(new)* |
| 3 | `Menu_Marketing_GameKampagne.Init` | Postfix | Applies multipliers to game campaign arrays |
| 4 | `Menu_Marketing_KonsoleKampagne.Init` | Postfix | Applies multipliers to console campaign arrays *(new)* |
| 5 | `Menu_Result_MarketingSpezial.Init` | Prefix (selective) | Handles Overhype (case 2) and Bombastic Ads (case 100) only |

### Key Design Decisions

- **Postfix instead of Prefix for campaign arrays**: The original mod hardcoded vanilla base values and applied multipliers from those. This mod reads the actual Inspector values once on first menu open, caches them, and multiplies from there — robust against game updates.
- **Selective Prefix for special marketing**: Only cases 2 (Overhype) and 100 (Bombastic Ads) are intercepted. Cases 0, 1, 3, 4 run the original vanilla logic untouched.
- **Disabled-path restore**: When the mod is disabled mid-session, campaign arrays are restored to vanilla values on next menu open.

---

## Compatibility

- **BepInEx 5.4.x (Mono)** — required
- **CustomSkillCapReloaded, EnhancedTrainingReloaded, MoreContractWork, ObjectCollisionRemoverReloaded, FlawlessAnyCombinationsReloaded** — fully compatible, no patch overlap
- **Original Marketing-Rebalancer**: Remove the old DLL — both share the same plugin GUID and cannot coexist

---

## Credits

Original mod: [Marketing-Rebalancer](https://github.com/Aerin-the-Lion/MGT2mod.Marketing-Rebalancer) by **Aerin-the-Lion**

---

## License

MIT
