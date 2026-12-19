using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// Anything a PlayerCommand can act on: the live player or an echo replaying a past life.
    /// </summary>
    public interface IPlayerActor
    {
        Vector2 Position { get; }
        bool IsEcho { get; }
        void SetMoveInput(float x);
        void Jump();
        void ReleaseJump();
        void Interact();
        bool HasAbility(AbilityType ability);
    }

    /// <summary>
    /// CRC: PlayerCommand (Command).
    /// Stores one action (move, jump, interact) with the time it happened, and executes that same
    /// action on whoever is given to it, the player or an echo.
    /// </summary>
    public abstract class PlayerCommand
    {
        /// <summary>Seconds since the start of the life this command belongs to.</summary>
        public float Time;

        public abstract void Execute(IPlayerActor actor);

        public PlayerCommand Stamp(float time)
        {
            Time = time;
            return this;
        }
    }

    public sealed class MoveCommand : PlayerCommand
    {
        public readonly float Direction;
        public MoveCommand(float direction) { Direction = direction; }
        public override void Execute(IPlayerActor actor) => actor.SetMoveInput(Direction);
        public override string ToString() => $"Move({Direction:0.##}) @ {Time:0.00}s";
    }

    public sealed class JumpCommand : PlayerCommand
    {
        public override void Execute(IPlayerActor actor) => actor.Jump();
        public override string ToString() => $"Jump @ {Time:0.00}s";
    }

    public sealed class JumpReleaseCommand : PlayerCommand
    {
        public override void Execute(IPlayerActor actor) => actor.ReleaseJump();
        public override string ToString() => $"JumpRelease @ {Time:0.00}s";
    }

    public sealed class InteractCommand : PlayerCommand
    {
        public override void Execute(IPlayerActor actor) => actor.Interact();
        public override string ToString() => $"Interact @ {Time:0.00}s";
    }

    /// <summary>
    /// One snapshot of the player taken every FixedUpdate. Echoes replay these snapshots for
    /// movement, which avoids the drift that replaying raw inputs through physics would cause.
    /// </summary>
    public struct RecordedFrame
    {
        public float Time;
        public Vector2 Position;
        public bool FacingRight;
        public bool Grounded;

        public RecordedFrame(float time, Vector2 position, bool facingRight, bool grounded)
        {
            Time = time;
            Position = position;
            FacingRight = facingRight;
            Grounded = grounded;
        }
    }

    /// <summary>A finished life: movement snapshots plus the timed list of commands.</summary>
    public class Recording
    {
        public readonly List<RecordedFrame> Frames = new List<RecordedFrame>(1024);
        public readonly List<PlayerCommand> Commands = new List<PlayerCommand>(64);
        public AbilityType Ability;
        public float AbilityDuration;
        public DeathCause Cause;
        public float Duration;

        public bool IsEmpty => Frames.Count == 0;
        public Vector2 FinalPosition => Frames.Count > 0 ? Frames[Frames.Count - 1].Position : Vector2.zero;
    }
}
