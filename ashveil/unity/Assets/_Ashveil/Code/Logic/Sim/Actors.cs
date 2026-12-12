using System.Collections.Generic;

namespace Ashveil.Logic.Sim
{
    public enum PlayerState { Idle, Move, Act, Dodge, Charge, Hurt, Exec, Dead }

    public enum BufferedInput { None, Attack, Dodge, Skill0, Skill1, Skill2 }

    /// <summary>Action en cours du joueur.</summary>
    public sealed class ActionRun
    {
        public ActionSpec Spec;
        public string Key => Spec.Key;
        public float T;
        public readonly HashSet<int> HitIds = new HashSet<int>();
        public int Tick = -1;
        public bool Started, Combo, Mark, OnoDone;
        public int Level = 1;          // niveau de charge du Couperet
        public float Step;
        public int AirHits;
        public Enemy Target;
    }

    /// <summary>Exécution en cours (cible en posture brisée).</summary>
    public sealed class ExecRun
    {
        public Enemy Target;
        public float T;
        public bool Final, Teleported, SecondSlash, Hit;
    }

    public sealed class Player
    {
        public const int Id = 0;

        public float X, Z, Y, Face, Kx, Kz;
        public int Hp, MaxHp;
        public PlayerState State;
        public float St;
        public ActionRun Act;
        public ExecRun Exec;
        public float ComboWindow;
        public int LastIndex;
        public float LastA4 = -9f;
        public BufferedInput Buffer;
        public float BufferT;
        public int DodgeCharges;
        public float DodgeRecharge, DodgeT, Ddx, Ddz;
        public bool IFrame, PerfectUsed;
        public float Mercy, Invuln, SlowT;
        public float Eveil, EveilT;
        public readonly float[] Cooldowns = new float[4];
        public float ChargeT;
        public int ChargeLevel;
        public Enemy Lock;
        public float Walk;
        public int Hits;
        public float HitT;
        public float Style, StyleIdle;
        public int Rank;
        public int LastSkill = -1;
        public float Hitstop;

        public bool Dead => State == PlayerState.Dead;
        public bool EveilActive => EveilT > 0;
        public float HpRatio => MaxHp > 0 ? (float)Hp / MaxHp : 0f;
    }

    public enum EnemyState { Spawn, Chase, Wind, Rec, Air, Down, Stun, Vanish, Intro, Trans }

    public sealed class Enemy
    {
        public int Id;
        public EnemySpec Spec;
        public float X, Z, Y, Vx, Vz, Vy, Face;
        public int Hp, MaxHp;
        public float Post, PostMax, PostT = 9f;
        public EnemyState State;
        public float St, Cd, HitT, Stun, Lunge, Hop;
        public int Orbit;
        public bool Dead, Decoy, Silent, Inv, SuperArmorNow, FuseOn, WallOk, Visible = true;
        public float DeadT;
        public Telegraph Tele, Flo;
        public int Phase;
        public float SumT, FloT;
        public string Attack;
        public bool TransPeak;
        public float Hitstop;

        public bool Targetable => !Dead && State != EnemyState.Spawn && Visible;
    }

    public sealed class LootDrop
    {
        /// <summary>-1 = matériau (Larme de Lune), sinon 0 Commun … 5 Mythique.</summary>
        public int Rarity;
        public string Name, Extra;
        public float X, Z, Y, Vx, Vz, Vy, T;
        public bool Magnet, Picked;
    }

    public sealed class CombatStats
    {
        public float Time;
        public int MaxCombo, BestRank, Perfects, Breaks, Executions, Kills;
        public readonly List<(string name, int rarity)> Loot = new List<(string, int)>();
    }
}
