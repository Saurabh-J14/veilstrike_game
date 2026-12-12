using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Veilstrike.Controls;

namespace Veilstrike.Combat
{
    /// <summary>
    /// Player's weapon inventory: hitscan shooting from the screen centre, ammo,
    /// reload, aim-down-sights FOV, noise for the stealth system.
    /// </summary>
    public class PlayerWeapons : MonoBehaviour
    {
        [SerializeField] Camera aimCamera;
        [SerializeField] Transform viewModelSocket;
        [SerializeField] List<WeaponDefinition> loadout = new List<WeaponDefinition>();
        [SerializeField] LayerMask hitMask = ~0;
        [SerializeField] AudioSource audioSource;
        [SerializeField] float aimFovLerp = 12f;
        [SerializeField] AudioClip switchSound;
        [SerializeField] AudioClip dryFireSound;

        class Slot { public WeaponDefinition def; public int mag; public int reserve; public GameObject model; }

        readonly List<Slot> slots = new List<Slot>();
        int current;
        float nextShotTime;
        bool reloading;
        bool triggerReleased = true;
        float defaultFov;

        /// <summary>Set by the third-person camera: the aim ray starts this far along the camera so it
        /// does not hit the player's own body.</summary>
        public float AimRayStartOffset { get; set; }

        public WeaponDefinition Current => slots.Count > 0 ? slots[current].def : null;
        public int Mag => slots.Count > 0 ? slots[current].mag : 0;
        public int Reserve => slots.Count > 0 ? slots[current].reserve : 0;
        public bool IsReloading => reloading;
        public bool IsAiming => GameInput.AimHeld && !Holstered;

        int zoomIndex = 1;
        /// <summary>Looking through a scope right now (zoomed in far enough that the scope picture shows).</summary>
        public bool Scoped { get; private set; }
        /// <summary>Current scope magnification (4x / 6x / 8x), 0 when not scoped.</summary>
        public float ZoomMagnification => Scoped && Current && Current.HasScope ? Current.ScopeZooms[Mathf.Clamp(zoomIndex, 0, Current.ScopeZooms.Length - 1)] : 0f;
        float ScopeFov(float magnification) => 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(defaultFov * 0.5f * Mathf.Deg2Rad) / magnification);
        /// <summary>Gun put away (H / HOLSTER): no shooting, hands free, quieter-looking. Fire or a weapon key draws it.</summary>
        public bool Holstered { get; private set; }
        public int CurrentIndex => current;

        public event Action AmmoChanged;
        /// <summary>Weapon picked, drawn or holstered (the third-person body swaps the gun in its hands).</summary>
        public event Action WeaponChanged;
        public event Action<IDamageable> HitTarget; // for hit markers

        void Start()
        {
            if (!aimCamera) aimCamera = Camera.main;
            defaultFov = aimCamera.fieldOfView;
            var chosen = Loadout.Resolve();   // picked in the Arsenal; the scene's list is the fallback
            if (chosen != null) loadout = chosen;
            foreach (var d in loadout) if (d) AddWeapon(d);
            Select(0);
        }

        public void AddWeapon(WeaponDefinition d)
        {
            var s = new Slot { def = d, mag = d.magazineSize, reserve = d.startingReserve };
            if (d.viewModelPrefab && viewModelSocket)
            {
                s.model = Instantiate(d.viewModelPrefab, viewModelSocket, false);
                s.model.SetActive(false);
            }
            slots.Add(s);
        }

        void Select(int i)
        {
            if (slots.Count == 0) return;
            if (current < slots.Count && slots[current].model) slots[current].model.SetActive(false);
            current = (i + slots.Count) % slots.Count;
            Holstered = false;
            if (slots[current].model) slots[current].model.SetActive(true);
            reloading = false;
            StopAllCoroutines();
            if (audioSource && switchSound && Time.timeSinceLevelLoad > 0.5f) audioSource.PlayOneShot(switchSound);
            switchStart = Time.time;
            AmmoChanged?.Invoke();
            WeaponChanged?.Invoke();
        }

        /// <summary>Pick a carried weapon by its slot (also draws it if holstered).</summary>
        public void SelectSlot(int i)
        {
            if (i < 0 || i >= slots.Count) return;
            if (i == current && !Holstered) return;
            Select(i);
        }

        /// <summary>Put the gun away or draw it again.</summary>
        public void SetHolstered(bool holster)
        {
            if (slots.Count == 0 || holster == Holstered) return;
            if (!holster) { Select(current); return; }
            Holstered = true;
            reloading = false;
            StopAllCoroutines();
            if (slots[current].model) slots[current].model.SetActive(false);
            if (audioSource && switchSound) audioSource.PlayOneShot(switchSound, 0.7f);
            AmmoChanged?.Invoke();
            WeaponChanged?.Invoke();
        }

        /// <summary>About 7x: guards at 150 m look like they are 20 m away.</summary>
        public const float BinocularsFov = 9f;

        void Update()
        {
            if (slots.Count == 0) return;
            var def = Current;

            // binoculars up: zoomed view, gun lowered out of sight, no shooting (fire or aim puts them away)
            if (GameInput.BinocularsOn && (GameInput.FireHeld || GameInput.AimHeld)) { GameInput.BinocularsOn = false; GameInput.AimHeld = false; triggerReleased = false; }
            if (GameInput.BinocularsOn)
            {
                aimCamera.fieldOfView = Mathf.Lerp(aimCamera.fieldOfView, BinocularsFov, Time.deltaTime * aimFovLerp);
                Scoped = false;
                GameInput.ZoomLookScale = Mathf.Clamp(aimCamera.fieldOfView / defaultFov, 0.12f, 1f) * 1.6f;
                var hidden = slots[current].model;
                if (hidden && hidden.activeSelf) hidden.SetActive(false);
                GameInput.ConsumeReload(); GameInput.ConsumeSwitchWeapon(); GameInput.ConsumeSlot(); GameInput.ConsumeHolster();
                return;
            }

            float targetFov = IsAiming ? def.aimFov : defaultFov;
            int zoom = GameInput.ConsumeZoom();
            var zooms = def.ScopeZooms;
            if (IsAiming && zooms.Length > 0)
            {
                if (zoom != 0)
                {
                    int was = zoomIndex;
                    zoomIndex = Mathf.Clamp(zoomIndex + zoom, 0, zooms.Length - 1);
                    if (was != zoomIndex && audioSource && switchSound) audioSource.PlayOneShot(switchSound, 0.25f);   // scope click
                }
                zoomIndex = Mathf.Clamp(zoomIndex, 0, zooms.Length - 1);
                targetFov = ScopeFov(zooms[zoomIndex]);
            }
            aimCamera.fieldOfView = Mathf.Lerp(aimCamera.fieldOfView, targetFov, Time.deltaTime * aimFovLerp);
            Scoped = IsAiming && def.HasScope && aimCamera.fieldOfView < defaultFov * 0.45f;
            GameInput.ZoomLookScale = IsAiming ? Mathf.Clamp(aimCamera.fieldOfView / defaultFov, 0.12f, 1f) * (Scoped ? 1.6f : 1f) : 1f;
            var held = slots[current].model;
            if (held && !Holstered && held.activeSelf == Scoped) held.SetActive(!Scoped);   // looking through the scope hides the gun

            if (GameInput.ConsumeHolster()) SetHolstered(!Holstered);
            int slot = GameInput.ConsumeSlot();
            if (slot >= 0) SelectSlot(slot);
            if (GameInput.ConsumeSwitchWeapon()) Select(Holstered ? current : current + 1);
            if (Holstered)
            {
                GameInput.ConsumeReload();
                if (!GameInput.FireHeld) triggerReleased = true;
                else if (triggerReleased) { triggerReleased = false; SetHolstered(false); }   // fire draws the gun
                return;
            }
            if (GameInput.ConsumeReload()) TryReload();
            if (AutoSwitchIfDry()) return;

            if (!GameInput.FireHeld) triggerReleased = true;
            bool wantsFire = GameInput.FireHeld && (def.automatic || triggerReleased);
            if (wantsFire && !reloading && Time.time >= nextShotTime)
            {
                triggerReleased = false;
                if (slots[current].mag > 0) Fire(def);
                else
                {
                    if (audioSource && dryFireSound && slots[current].reserve <= 0) audioSource.PlayOneShot(dryFireSound);
                    nextShotTime = Time.time + 0.3f;
                    TryReload();
                }
            }
        }

        AudioSource fireSource;
        float drySince = -1f;

        /// <summary>Gun in hand is completely out (magazine and spares): after a beat, change to a gun that still has ammo.</summary>
        bool AutoSwitchIfDry()
        {
            var s = slots[current];
            if (s.mag > 0 || s.reserve > 0 || reloading) { drySince = -1f; return false; }
            if (drySince < 0f) { drySince = Time.time; return false; }
            if (Time.time - drySince < 0.35f) return false;
            for (int k = 1; k < slots.Count; k++)
            {
                int i = (current + k) % slots.Count;
                if (slots[i].mag + slots[i].reserve <= 0) continue;
                drySince = -1f;
                UI.HUD.ShowMessage($"OUT OF AMMO  -  SWITCHED TO {slots[i].def.displayName.ToUpperInvariant()}", 2.5f);
                Select(i);
                return true;
            }
            return false;
        }

        /// <summary>A shot of ours hit someone: (headshot, killed). HUD hit marker, mission stats.</summary>
        public static event Action<bool, bool> PlayerHit;
        /// <summary>Every trigger pull that fired (mission stats: accuracy).</summary>
        public static event Action<WeaponDefinition> PlayerFired;
        Player.PlayerController kickTarget;

        void Fire(WeaponDefinition def)
        {
            PlayerFired?.Invoke(def);
            bool anyHit = false, anyHead = false, anyKill = false;
            nextShotTime = Time.time + def.SecondsBetweenShots;
            slots[current].mag--;
            AmmoChanged?.Invoke();

            if (audioSource && def.fireSound)
            {
                // own source so the pitch change (no two shots identical) doesn't touch reload / switch sounds
                if (!fireSource)
                {
                    fireSource = gameObject.AddComponent<AudioSource>();
                    fireSource.playOnAwake = false;
                    fireSource.spatialBlend = audioSource.spatialBlend;
                    fireSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
                }
                fireSource.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
                fireSource.PlayOneShot(def.fireSound, UnityEngine.Random.Range(0.88f, 1f));
            }
            NoiseSystem.Emit(transform.position, def.EffectiveNoise,
                def.suppressed ? NoiseKind.SuppressedShot : NoiseKind.Gunshot, gameObject);

            var muzzle = CurrentMuzzle();
            if (muzzle && muzzle.gameObject.activeInHierarchy) ShotFX.Flash(muzzle, aimCamera.transform.forward, OverrideMuzzle == muzzle ? 0.22f : 0.12f, def.suppressed);

            float spread = IsAiming ? def.aimSpread : def.hipSpread;
            for (int p = 0; p < Mathf.Max(1, def.pelletsPerShot); p++)
            {
                var cam = aimCamera.transform;
                var dir = Quaternion.Euler(UnityEngine.Random.Range(-spread, spread),
                                           UnityEngine.Random.Range(-spread, spread), 0f) * cam.forward;
                var origin = cam.position + cam.forward * AimRayStartOffset;
                Vector3 end = origin + dir * def.range;
                if (Physics.Raycast(origin, dir, out var hit, def.range, hitMask, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var dmg = hit.collider.GetComponent<IDamageable>() ?? hit.collider.GetComponentInParent<IDamageable>();
                    if (dmg != null && !hit.collider.transform.IsChildOf(transform))
                    {
                        float zone = dmg is Hitbox ? 1f : Hitbox.BodyMultiplier(hit.collider, hit.point);   // legs / arms take less
                        var victim = hit.collider.GetComponentInParent<Health>();
                        bool wasAlive = victim && !victim.IsDead;
                        dmg.TakeDamage(def.damage * zone, gameObject, hit.point);
                        HitTarget?.Invoke(dmg);
                        anyHit = true;
                        if (hit.collider.TryGetComponent<Hitbox>(out var zoneBox) && zoneBox.damageMultiplier > 1f) anyHead = true;
                        if (wasAlive && victim.IsDead) anyKill = true;
                    }
                    if (dmg != null) CombatAudio.PlayAt(CombatAudio.Instance ? CombatAudio.Instance.hitFlesh : null, hit.point, 0.9f, 0.5f);
                    else CombatAudio.Impact(hit.point, hit.collider);
                    if (def.impactEffect)
                        Destroy(Instantiate(def.impactEffect, hit.point, Quaternion.LookRotation(hit.normal)), 2f);
                    else if (dmg != null)   // people bleed; everything else kicks up dust
                        ShotFX.Blood(hit.point, dir, hit.collider.TryGetComponent<Hitbox>(out var hb) && hb.damageMultiplier > 1f ? 1.5f : 1f);
                    else
                        ShotFX.Impact(hit.point, hit.normal, false);
                }
                // occasional tracer streak (real rifles don't show one every shot)
                if (!def.suppressed && muzzle && ++shotCount % 4 == 0) ShotFX.Tracer(muzzle.position, end);
            }
            recoil = Mathf.Min(recoil + (def.suppressed ? 0.6f : 1f), 2.5f);
            if (anyHit) PlayerHit?.Invoke(anyHead, anyKill);

            // camera kick: heavier guns kick harder, aiming steadies it
            if (!kickTarget) kickTarget = GetComponent<Player.PlayerController>();
            if (kickTarget)
            {
                float kick = Mathf.Clamp(def.damage * Mathf.Max(1, def.pelletsPerShot) / 40f, 0.25f, 2.2f) * (IsAiming ? 0.5f : 1f) * (def.suppressed ? 0.7f : 1f);
                kickTarget.AddRecoil(kick, UnityEngine.Random.Range(-0.25f, 0.25f) * kick);
            }
            // brass out of the ejection port (first person only, where you can see it)
            if (muzzle && muzzle.gameObject.activeInHierarchy && !Scoped)
            {
                var cam = aimCamera.transform;
                ShotFX.Shell(muzzle.position - cam.forward * 0.3f + cam.right * 0.04f, cam.right, cam.up);
            }
        }

        // ---- first-person gun motion: recoil, walk bob, sway, sprint, aim, reload, switch
        [Header("Gun motion (first person)")]
        [SerializeField] Vector3 aimPosition = new Vector3(0f, -0.115f, 0.33f);
        [SerializeField] Vector3 sprintOffset = new Vector3(-0.06f, -0.06f, -0.02f);
        [SerializeField] Vector3 sprintRotation = new Vector3(18f, -38f, 12f);

        int shotCount;
        float recoil, reloadStart = -10f, switchStart = -10f, aimBlend, sprintBlend, bobTime;
        Vector3 socketBasePos, swayPos;
        Quaternion socketBaseRot, lastCamRot;
        bool socketBaseSet;
        Player.PlayerController mover;

        void LateUpdate()
        {
            if (!viewModelSocket) return;
            if (!socketBaseSet)
            {
                socketBasePos = viewModelSocket.localPosition;
                socketBaseRot = viewModelSocket.localRotation;
                lastCamRot = aimCamera ? aimCamera.transform.rotation : Quaternion.identity;
                mover = GetComponent<Player.PlayerController>();
                socketBaseSet = true;
            }
            float dt = Time.deltaTime;

            // aim / sprint blends
            bool sprinting = mover && mover.IsSprinting && !reloading;
            aimBlend = Mathf.MoveTowards(aimBlend, IsAiming && !reloading && !sprinting ? 1f : 0f, dt * 6f);
            sprintBlend = Mathf.MoveTowards(sprintBlend, sprinting ? 1f : 0f, dt * 5f);
            float aimS = Mathf.SmoothStep(0f, 1f, aimBlend), sprS = Mathf.SmoothStep(0f, 1f, sprintBlend);

            Vector3 pos = Vector3.Lerp(socketBasePos, aimPosition, aimS) + sprintOffset * sprS;
            Vector3 rot = sprintRotation * sprS;

            // walk bob (smaller when aiming)
            float speed = mover ? mover.GroundSpeed : 0f;
            if (speed > 0.2f) bobTime += dt * Mathf.Lerp(7f, 13f, Mathf.InverseLerp(2f, 6f, speed));
            float bobAmt = Mathf.Clamp01(speed / 4f) * (1f - aimS * 0.85f);
            pos += new Vector3(Mathf.Sin(bobTime) * 0.012f, -Mathf.Abs(Mathf.Cos(bobTime)) * 0.014f, 0f) * bobAmt;
            rot += new Vector3(0f, 0f, Mathf.Sin(bobTime) * 1.5f * bobAmt);

            // sway: the gun lags behind camera turns
            if (aimCamera)
            {
                var delta = Quaternion.Inverse(lastCamRot) * aimCamera.transform.rotation;
                lastCamRot = aimCamera.transform.rotation;
                Vector3 e = delta.eulerAngles;
                float yaw = Mathf.DeltaAngle(0f, e.y), pitch = Mathf.DeltaAngle(0f, e.x);
                Vector3 target = new Vector3(-yaw, pitch, 0f) * 0.0025f * (1f - aimS * 0.8f);
                swayPos = Vector3.Lerp(swayPos, Vector3.ClampMagnitude(target, 0.04f), dt * 10f);
                pos += swayPos;
                rot += new Vector3(swayPos.y * 120f, swayPos.x * 120f, swayPos.x * -200f);
            }

            // reload: tilt down and roll, magazine "jolt" in the middle, back up
            if (reloading && Current != null)
            {
                float p = Mathf.Clamp01((Time.time - reloadStart) / Mathf.Max(0.1f, Current.reloadSeconds));
                float down = p < 0.2f ? Mathf.SmoothStep(0, 1, p / 0.2f) : p > 0.8f ? Mathf.SmoothStep(1, 0, (p - 0.8f) / 0.2f) : 1f;
                float jolt = Mathf.Exp(-Mathf.Pow((p - 0.55f) / 0.03f, 2f));
                pos += new Vector3(-0.03f, -0.09f, -0.02f) * down + new Vector3(0f, 0.015f, 0.01f) * jolt;
                rot += new Vector3(-15f + 6f * jolt, 10f, 30f) * down;
            }

            // weapon switch: new gun comes up from below
            float sw = Mathf.Clamp01((Time.time - switchStart) / 0.35f);
            if (sw < 1f)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, sw);
                pos += new Vector3(0f, -0.25f, -0.05f) * k;
                rot += new Vector3(35f, 0f, 0f) * k;
            }

            // recoil kick
            recoil = Mathf.MoveTowards(recoil, 0f, dt * 12f);
            float r = recoil * (IsAiming ? 0.5f : 1f);
            pos += new Vector3(0f, 0.004f * r, -0.025f * r);
            rot += new Vector3(-4f * r, 0f, 0f);

            viewModelSocket.localPosition = pos;
            viewModelSocket.localRotation = socketBaseRot * Quaternion.Euler(rot);
        }

        /// <summary>The "Muzzle" marker of the shown gun (third-person body gun first), else the socket.</summary>
        Transform CurrentMuzzle()
        {
            if (OverrideMuzzle && OverrideMuzzle.gameObject.activeInHierarchy) return OverrideMuzzle;
            var m = slots[current].model;
            if (m)
            {
                foreach (var t in m.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Muzzle") return t;
                return m.transform;
            }
            return viewModelSocket;
        }

        /// <summary>Set by the third-person view to flash from the body's rifle instead of the hidden view model.</summary>
        public Transform OverrideMuzzle { get; set; }

        void TryReload()
        {
            var s = slots[current];
            if (reloading || s.reserve <= 0 || s.mag >= s.def.magazineSize) return;
            StartCoroutine(ReloadRoutine(s));
        }

        IEnumerator ReloadRoutine(Slot s)
        {
            reloading = true;
            reloadStart = Time.time;
            AmmoChanged?.Invoke();
            if (audioSource && s.def.reloadSound) audioSource.PlayOneShot(s.def.reloadSound);
            yield return new WaitForSeconds(s.def.reloadSeconds);
            int take = Mathf.Min(s.def.magazineSize - s.mag, s.reserve);
            s.mag += take;
            s.reserve -= take;
            reloading = false;
            AmmoChanged?.Invoke();
        }

        public void AddAmmo(string weaponId, int amount)
        {
            foreach (var s in slots) if (s.def.weaponId == weaponId) s.reserve += amount;
            AmmoChanged?.Invoke();
        }

        // ---------------------------------------------------------------- pickups
        /// <summary>Most weapons the agent can carry (sidearm + two primaries).</summary>
        public const int MaxWeapons = 3;

        public int WeaponCount => slots.Count;
        public bool HasWeapon(string weaponId) => slots.Exists(x => x.def.weaponId == weaponId);
        public bool IsFull => slots.Count >= MaxWeapons;

        /// <summary>Most spare rounds carried for a weapon.</summary>
        public static int MaxReserve(WeaponDefinition d) => Mathf.Max(d.startingReserve, d.magazineSize * 4) * 2;

        /// <summary>Adds rounds for a weapon you already carry. Returns how many were actually taken.</summary>
        public int TakeAmmo(string weaponId, int amount)
        {
            var slot = slots.Find(x => x.def.weaponId == weaponId);
            if (slot == null) return 0;
            int take = Mathf.Clamp(MaxReserve(slot.def) - slot.reserve, 0, amount);
            slot.reserve += take;
            if (take > 0) AmmoChanged?.Invoke();
            return take;
        }

        /// <summary>Adds a new weapon with the given ammo and switches to it.</summary>
        public void Give(WeaponDefinition d, int mag, int reserve)
        {
            AddWeapon(d);
            var slot = slots[slots.Count - 1];
            slot.mag = Mathf.Clamp(mag, 0, d.magazineSize);
            slot.reserve = Mathf.Clamp(reserve, 0, MaxReserve(d));
            Select(slots.Count - 1);   // picking a gun up also draws it
        }

        /// <summary>
        /// Removes the weapon that a swap gives up: the one in your hands, unless that is your only
        /// sidearm slot (index 0), in which case the last primary. Returns its def and ammo so it can be dropped.
        /// </summary>
        public WeaponDefinition RemoveForSwap(out int mag, out int reserve)
        {
            int i = current == 0 && slots.Count > 1 ? slots.Count - 1 : current;
            var slot = slots[i];
            mag = slot.mag;
            reserve = slot.reserve;
            if (slot.model) Destroy(slot.model);
            slots.RemoveAt(i);
            current = Mathf.Clamp(current, 0, slots.Count - 1);
            if (current == i || current >= slots.Count) current = 0;
            WeaponChanged?.Invoke();
            return slot.def;
        }

        /// <summary>Mag / reserve for the HUD weapon list.</summary>
        public void GetSlot(int i, out WeaponDefinition def, out int mag, out int reserve, out bool selected)
        {
            def = slots[i].def; mag = slots[i].mag; reserve = slots[i].reserve; selected = i == current;
        }
    }
}
