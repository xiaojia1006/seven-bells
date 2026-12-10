using System.Collections.Generic;
using UnityEngine;

namespace FantasyKingdom.Combat
{
    public static class EnemyAttackTokens
    {
        struct Lease { public EnemyBrain owner; public float expires; public int cost; }
        static readonly List<Lease> Leases = new List<Lease>();
        public static int Capacity = 2;
        public const float HoldLimit = 2.5f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() { Leases.Clear(); Capacity = 2; }
        public static bool Owns(EnemyBrain owner)
        {
            Prune(); return Leases.Exists(x => x.owner == owner);
        }
        static void Prune() { Leases.RemoveAll(x => !x.owner || !x.owner.isActiveAndEnabled || x.owner.IsDead || Time.time >= x.expires); }
        public static bool TryAcquire(EnemyBrain owner, int cost)
        {
            Prune();
            if (Leases.Exists(x => x.owner == owner)) return true;
            int used = 0; foreach (var lease in Leases) used += lease.cost;
            cost = Mathf.Max(1, cost);
            if (!owner || used + cost > Mathf.Max(1, Capacity)) return false;
            Leases.Add(new Lease { owner = owner, expires = Time.time + HoldLimit, cost = cost }); return true;
        }
        public static void Release(EnemyBrain owner) { Leases.RemoveAll(x => x.owner == owner); }
        public static int Count { get { Prune(); return Leases.Count; } }
    }
}
