# README

## 1. Blackboard design (team-wide memory)

The blackboard is a shared “team brain” that stores:

1. **Global alert / chase context**

    * Whether the team has entered **Alert**.
    * Whether the team has entered **Chase**.
    * Used to pull other NPCs into Alert or Chase.

2. **Team last-known player info**

    * A **world position** where the player was last seen by *any* NPC.
    * A **timestamp** for when this info was updated.
    * An **update cooldown** (e.g. 5 seconds):

        * Even if many NPCs see the player, the blackboard only accepts a new position at most once per cooldown window.
    * A **freshness duration** (e.g. 10 seconds):

        * Within this window, the info is considered **fresh**: someone in the team has seen the player recently.
        * After this window passes with no updates, the info is considered **stale**: nobody has seen the player for a while.

3. **Who writes to the blackboard**

    * When an NPC **first enters Chase** from a non-Chase state:

        * It records the player’s position to the blackboard.
        * It triggers a **team chase start**: all non-dead NPCs are invited to enter Chase using that position.
    * While in Chase, any NPC that **currently sees the player**:

        * Continuously *tries* to update the team last-known position.
        * The blackboard only actually updates if the cooldown has expired since the last update.

4. **Who reads from the blackboard**

    * NPCs in **Chase** or **Alert**:

        * May read the last-known position, but only if it is still **fresh**.
        * If fresh: they treat it as reliable and keep chasing.
        * If stale: they treat it as “the team really lost the target”.

Dead (Sleep) NPCs are **unregistered** and do not read or write anything.

---

## 2. Per-NPC state machine (logical behavior)

Each NPC has these states:

* **Idle** – standing still, relaxed.
* **Patrol** – moving along waypoints.
* **Warn** – investigating a suspicious point (soft alert).
* **Alert** – high alert, searching around last-known areas.
* **Chase** – actively pursuing the player.
* **Attack** – close-range attack.
* **Sleep** – dead / permanently disabled.

### Idle

* Waits for a short time, then goes to **Patrol**.
* If it clearly sees the player:

    * Stores that position as a **suspicious point**.
    * Transitions to **Warn**.

### Patrol

* Moves between patrol points.
* If the player gets close or enters its field of view:

    * Records the player’s position as a suspicious point.
    * Transitions to **Warn**.
* If the blackboard announces a **team chase start**:

    * And this NPC is alive and not in Alert / Chase / Attack:
    * Immediately transitions to **Chase**, using the team last-known position.
* If the blackboard has already spread **Alert**:

    * And this NPC is alive and in a low state (Idle / Patrol / Warn):
    * It can be pulled into **Alert**.

### Warn (investigation)

* Moves quickly toward the **suspicious position**.
* Once close enough:

    * Stops moving.
    * Rotates on the spot (e.g. 360°) to search.
* During this scan:

    * If it sees the player clearly for long enough:

        * Confirms the target as the player.
        * Transitions to **Chase**.
        * Notifies the blackboard that the team has entered Chase and uploads the player’s position (if not already chasing).
    * If it completes the scan without confirming the player:

        * Returns to **Patrol**.
* If, while in Warn, it receives a **team chase start** announcement:

    * Immediately drops investigation and transitions to **Chase** using the team last-known position.

### Chase (team-unified pursuit)

There are two “sources of truth” for the target position:

* **Local vision chase** – this NPC currently sees the player.
* **Blackboard-driven chase** – this NPC does not see the player, but someone else does (info is fresh).

While in Chase:

1. **If the NPC currently sees the player:**

    * It sets its internal target to the **actual player position**.
    * It resets its own “chase lose timer” (how long it is allowed to chase with no info).
    * It becomes an **information source**, periodically pushing updates to the blackboard (obeying the global cooldown).
    * As long as this continues, it will not downgrade to Alert.

2. **If the NPC does *not* see the player:**

    * It checks if the blackboard has **fresh** last-known info:

        * If **fresh**:

            * It considers this “someone else is still watching the player”.
            * It uses the blackboard position as its chase target.
            * It keeps its “chase lose timer” topped up, so it doesn’t drop out of Chase.
        * If **stale**:

            * It assumes “nobody in the team has seen the player for a while”.
            * Now its own internal **chase lose timer starts counting down for real**.
            * While the timer is running, it still heads toward its best-known target position.
            * When that timer reaches zero with no new info:

                * It transitions from **Chase** to **Alert**.

3. **Attack distance**

    * If the NPC can see the player and is within attack range:

        * It transitions from **Chase** to **Attack**.

### Alert (high alert search)

Entry conditions:

* From **Chase**:

    * When the blackboard info is stale and the NPC’s own chase lose timer has expired.
    * This means the team has really lost sight of the player.
* From lower states (Idle, Patrol, Warn):

    * When an Alert broadcast spreads from the blackboard (delayed alert), and the NPC is alive and not already in Alert / Chase / Attack.

Behavior:

* Moves around and searches near its last-known or shared last-known positions.
* While in Alert:

    * If it sees the player itself:

        * Immediately transitions to **Chase**.
        * May trigger a new team chase start if this is a fresh confirmation.
    * If the blackboard receives a newly updated last-known player position:

        * And this update is newer than what the NPC has already used:

            * It transitions (back) to **Chase**, using that new team position.
* If it cannot see the player and **no fresh blackboard updates appear** within the Alert duration:

    * It assumes the threat has passed.
    * It transitions from **Alert** back to **Patrol**.

### Attack

* Condition: player visible and within attack range.
* Behavior:

    * Stop moving, face the player, perform attack actions.
* Exit:

    * If the player runs out of melee range but remains visible:

        * Return to **Chase**.
    * If the player becomes invisible (occluded or out of sight):

        * Transition to **Alert** and let the usual unified chase logic decide whether Chase can be resumed (based on blackboard info).

### Sleep (death)

* Once the NPC enters Sleep (killed / permanently disabled):

    * It stops moving and stops perceiving.
    * It is **removed** from the blackboard’s active NPC list.
    * It **never** responds to Alert or Chase broadcasts.
    * It never transitions out of Sleep.

---

## 3. Local perspective vs. blackboard perspective

You can think of each NPC’s decision-making priority like this:

1. **Local vision**

    * If it can see the player:

        * Local vision is the highest priority.
        * Movement and state changes are driven by the actual player position.
        * It becomes a **source** of information for the blackboard.
        * As long as it keeps seeing the player, it will not downgrade to Alert.

2. **Blackboard info**

    * If it cannot see the player but the blackboard has **fresh** last-known info:

        * It assumes “someone else in the team still sees the player”.
        * It stays in **Chase** (or re-enters Chase from Alert).
        * It chases **toward the blackboard position** and keeps its chase lose timer from expiring.

3. **No info**

    * If it cannot see the player and the blackboard’s info is **stale**:

        * It assumes “the whole team has lost the player”.
        * Its chase lose timer runs down.
        * Once that timer hits zero:

            * It falls back to **Alert** and starts searching locally.
    * After Alert time passes with no new local or blackboard info:

        * It returns to **Patrol** (back to normal).

4. **Global effect**

    * As long as **at least one NPC** is seeing the player and periodically updating the blackboard,
      all NPCs that are already in Chase will keep chasing and will not consider the target lost.
    * Only when **no one sees the player** for long enough that the blackboard info becomes stale and individual chase timers expire,
      the entire chasing group will naturally downgrade into Alert, and then back to Patrol.
    * Dead NPCs never affect or are affected by this shared logic.

---

## 4. Per-NPC state machine (with blackboard-triggered transitions)
[Online interactive view](https://www.mermaidchart.com/play?utm_source=mermaid_live_editor&utm_medium=share#pako:eNqdVMGK20AM_RUR2JIUTKFHHwrb3UuhLAs99FD3INuyPWQ8Y2bkTUvpv1czY8eOky60OSWj96SnJym_dpWtaZfvPCPTo8LWYZ-9vC8MyOfb2--QZR_gU62pMOnt7g4-2wo1sEPjFStrfIoEVIQ_Izurc1DhgVVPQBoHT_UG9xWdycETeRg0_iQ310gJVpgUBkPo4B340Q-qUnacCgdMBD906OkiI2hrWiBjx7YrCrOvrGmU64HRtcSHDX8W7is00CijfCeiC2MsTEQM_c4yY7lIvGfG6nhZ-Y0QT4o7ZQBjGMSwlhI1EdaiJ5YdGWwDPWkiSVDKT89Ka3hRXpX6mn6vyXEufXop7VXbRf6lnyuhCc2EPSjTWEmOMo2gVcepVhEahuaAfgzKzVOLzL-4vEXMPmJ8udiAaKahU6y-2qlHQu42-_FFPBhyOEr7s4rVZtyIngd5I7aouxFcDLrFXMzeRM_qn6yYpdhD42yfUCkWv0aq3FIOe2l-uZvDKsNHLTVKi67O2Km2JTH--sRW7U-TbLUtZWzJaT84wuDxPupAY7mTOT49Pxw21r7CvnTyNeAm57QXEzQtkqyX4yAobpxGz9nR2JOBwfrDVU__mWF7___Kv1rtsJ-NI98thxIylOcZwTjU8n9ZS4Ld7z-Errtf)
```mermaid
stateDiagram-v2
    [*] --> Idle

    %% Local transitions
    Idle --> Patrol: idle time elapsed
    Idle --> Warn: sees player

    Patrol --> Warn: player near / suspicious
    Warn --> Chase: sees player long enough\n(confirm target)
    Warn --> Patrol: scan finished\nno confirmation

    Chase --> Attack: sees player &\nwithin attack range
    Attack --> Chase: player out of melee\nbut still visible
    Attack --> Alert: loses sight of player

    Chase --> Alert: team info stale &\nlocal chase timer expired
    Alert --> Chase: sees player
    Alert --> Patrol: alert time elapsed\nno new info

    %% Death
    Idle --> Sleep: killed
    Patrol --> Sleep: killed
    Warn --> Sleep: killed
    Alert --> Sleep: killed
    Chase --> Sleep: killed
    Attack --> Sleep: killed

    %% No exits from Sleep
    Sleep --> [*]: (no transition)

    %% Blackboard-triggered transitions
    Patrol --> Alert: global alert spread\n(from another NPC)
    Idle --> Alert: global alert spread
    Warn --> Alert: global alert spread

    Idle --> Chase: global chase start\n(team last-known pos)
    Patrol --> Chase: global chase start\n(team last-known pos)
    Warn --> Chase: global chase start\n(team last-known pos)
    Alert --> Chase: new fresh team info\n(blackboard updated)
```