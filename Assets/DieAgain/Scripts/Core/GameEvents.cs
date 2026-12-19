using UnityEngine;

namespace DieAgain
{
    public enum DeathCause
    {
        None,
        Electric,
        Fire,
        Laser,
        Spikes,
        Fall,
        Enemy
    }

    public enum AbilityType
    {
        None,
        Charged,        // from an electric death: can power terminals
        HeatResistance  // from a fire death: can walk through fire
    }

    public enum EchoMode
    {
        Replay, // the echo replays the whole recorded life, then rests where it died
        Static  // the echo appears where the player died and stays still
    }

    // ---------------- Events carried by the EventBus ----------------

    public struct LevelStartedEvent
    {
        public string SceneName;
        public LevelConfig Config;
    }

    public struct PlayerDiedEvent
    {
        public DeathCause Cause;
        public Vector2 Position;
        public int DeathCount;
        public int DeathsRemaining;
    }

    public struct PlayerRespawnedEvent
    {
        public Vector2 Position;
    }

    public struct PlayerStateChangedEvent
    {
        public PlayerStateId Previous;
        public PlayerStateId Current;
    }

    public struct EchoCreatedEvent
    {
        public Echo Echo;
        public int ActiveEchoes;
    }

    public struct EchoRemovedEvent
    {
        public Echo Echo;
        public int ActiveEchoes;
    }

    public struct EchoUsedEvent
    {
        public Echo Echo;
        public string How;
    }

    public struct SwitchActivatedEvent
    {
        public string Id;
        public Component Source; // a Switch or a SecuritySensor
        public bool ByEcho;
    }

    public struct SwitchReleasedEvent
    {
        public string Id;
        public Component Source;
    }

    public struct DoorStateChangedEvent
    {
        public Door Door;
        public bool Open;
    }

    public struct CheckpointReachedEvent
    {
        public Checkpoint Checkpoint;
        public Vector2 RespawnPosition;
    }

    public struct AbilityChangedEvent
    {
        public AbilityType Ability;
        public float Duration;
    }

    public struct HazardStateChangedEvent
    {
        public Hazard Hazard;
        public bool Active;
    }

    public struct SecretFoundEvent
    {
        public Secret Secret;
    }

    public struct CorruptionChangedEvent
    {
        public float Level; // 0 = clean, 1 = fully corrupted
    }

    public struct TerminalMessageEvent
    {
        public string Text;
        public float Duration;
    }

    public struct LevelCompletedEvent
    {
        public string SceneName;
    }

    public struct LevelFailedEvent
    {
        public string Reason;
    }
}
