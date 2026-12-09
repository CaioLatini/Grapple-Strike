using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Persistent per-connection object (NGO player object): name, team, score and loadout. Survives scene changes.</summary>
    public class PlayerSession : NetworkBehaviour
    {
        public static readonly List<PlayerSession> All = new List<PlayerSession>();
        public static PlayerSession Local;

        public NetworkVariable<FixedString32Bytes> playerName = new NetworkVariable<FixedString32Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<int> team = new NetworkVariable<int>(0);
        public NetworkVariable<int> kills = new NetworkVariable<int>(0);
        public NetworkVariable<int> deaths = new NetworkVariable<int>(0);
        public NetworkVariable<int> primary = new NetworkVariable<int>(WeaponDB.AR7, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<int> secondary = new NetworkVariable<int>(WeaponDB.P9, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<int> melee = new NetworkVariable<int>(WeaponDB.Katana, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>Weapon skins picked in the Arsenal, 4 bits per weapon id (WeaponSkins.PackSelection).</summary>
        public NetworkVariable<ulong> skins = new NetworkVariable<ulong>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public string Name => playerName.Value.IsEmpty ? "..." : playerName.Value.ToString();
        public bool IsHostPlayer => OwnerClientId == NetworkManager.ServerClientId;

        public override void OnNetworkSpawn()
        {
            if (!All.Contains(this)) All.Add(this);
            DontDestroyOnLoad(gameObject);
            if (IsServer) team.Value = PickTeam();
            skins.OnValueChanged += OnSkinsChanged;
            if (IsOwner)
            {
                Local = this;
                playerName.Value = Str.Fixed32(GameSettings.PlayerName);
                primary.Value = WeaponDB.IsValidFor(GameSettings.Primary, WeaponSlot.Primary) ? GameSettings.Primary : WeaponDB.AR7;
                secondary.Value = WeaponDB.IsValidFor(GameSettings.Secondary, WeaponSlot.Secondary) ? GameSettings.Secondary : WeaponDB.P9;
                melee.Value = WeaponDB.IsValidFor(GameSettings.Melee, WeaponSlot.Melee) ? GameSettings.Melee : WeaponDB.Katana;
                skins.Value = WeaponSkins.PackSelection();
            }
        }

        void OnSkinsChanged(ulong a, ulong b)
        {
            var av = PlayerAvatar.FindByClient(OwnerClientId);
            if (av != null && av.visuals != null) av.visuals.RefreshWorldWeapon();
        }

        public override void OnNetworkDespawn()
        {
            skins.OnValueChanged -= OnSkinsChanged;
            All.Remove(this);
            if (Local == this) Local = null;
        }

        int PickTeam()
        {
            int a = 0, b = 0;
            foreach (var s in All)
            {
                if (s == this || s == null) continue;
                if (s.team.Value == 0) a++; else b++;
            }
            return a <= b ? 0 : 1;
        }

        public static PlayerSession ForClient(ulong id)
        {
            foreach (var s in All) if (s != null && s.OwnerClientId == id) return s;
            return null;
        }

        public static int CountTeam(int t)
        {
            int n = 0;
            foreach (var s in All) if (s != null && s.team.Value == t) n++;
            return n;
        }

        [Rpc(SendTo.Server, RequireOwnership = true)]
        public void RequestTeamRpc(int t)
        {
            t = Mathf.Clamp(t, 0, 1);
            if (t == team.Value) return;
            if (GameState.Instance != null && GameState.Instance.CurrentPhase != MatchPhase.Lobby) return;
            int count = 0;
            foreach (var s in All) if (s != this && s.team.Value == t) count++;
            if (count < GameState.MaxTeamSize) team.Value = t;
        }

        /// <summary>Owner only. Saves the choice and, during freeze time, re-equips right away.</summary>
        public void SetLoadout(WeaponSlot slot, int id)
        {
            if (!IsOwner || !WeaponDB.IsValidFor(id, slot)) return;
            switch (slot)
            {
                case WeaponSlot.Primary: primary.Value = id; GameSettings.Primary = id; break;
                case WeaponSlot.Secondary: secondary.Value = id; GameSettings.Secondary = id; break;
                case WeaponSlot.Melee: melee.Value = id; GameSettings.Melee = id; break;
            }
            var gs = GameState.Instance;
            var av = PlayerAvatar.Local;
            if (gs != null && gs.CurrentPhase == MatchPhase.Freeze && av != null && av.alive.Value) av.weapons.ResetForRound();
        }
    }
}
