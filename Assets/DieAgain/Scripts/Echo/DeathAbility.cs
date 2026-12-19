using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: DeathAbility (Component).
    /// Maps a cause of death to an ability (electric gives Charged, fire gives Heat Resistance),
    /// turns the ability on for the next life and ends it when its time runs out, lets ability-specific
    /// objects check whether the player currently has it, and exposes the ability and timer for the HUD.
    /// </summary>
    public class DeathAbility : MonoBehaviour
    {
        [SerializeField] private float chargedDuration = 8f;
        [SerializeField] private float heatResistanceDuration = 6f;

        public AbilityType Active { get; private set; } = AbilityType.None;
        public AbilityType Pending { get; private set; } = AbilityType.None;
        public float TimeRemaining { get; private set; }
        public float Duration { get; private set; }
        public bool IsActive => Active != AbilityType.None && TimeRemaining > 0f;

        public static AbilityType AbilityFor(DeathCause cause)
        {
            switch (cause)
            {
                case DeathCause.Electric: return AbilityType.Charged;
                case DeathCause.Fire: return AbilityType.HeatResistance;
                default: return AbilityType.None;
            }
        }

        public float DurationFor(AbilityType ability)
        {
            switch (ability)
            {
                case AbilityType.Charged: return chargedDuration;
                case AbilityType.HeatResistance: return heatResistanceDuration;
                default: return 0f;
            }
        }

        public bool Has(AbilityType ability) => ability != AbilityType.None && IsActive && Active == ability;

        /// <summary>Called by DeathHandler. Any running ability ends with the life; the cause decides the next one.</summary>
        public void SetPendingFromCause(DeathCause cause)
        {
            if (Active != AbilityType.None) Deactivate();
            Pending = AbilityFor(cause);
        }

        /// <summary>Called at the start of the next life. Returns the ability that was switched on.</summary>
        public AbilityType ActivatePending()
        {
            var ability = Pending;
            Pending = AbilityType.None;
            if (ability == AbilityType.None) return AbilityType.None;

            Active = ability;
            Duration = DurationFor(ability);
            TimeRemaining = Duration;
            EventBus.Raise(new AbilityChangedEvent { Ability = Active, Duration = Duration });
            EventBus.Raise(new TerminalMessageEvent { Text = MessageFor(ability), Duration = 2.5f });
            return ability;
        }

        private void Update()
        {
            if (Active == AbilityType.None) return;
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f) Deactivate();
        }

        private void Deactivate()
        {
            Active = AbilityType.None;
            TimeRemaining = 0f;
            Duration = 0f;
            EventBus.Raise(new AbilityChangedEvent { Ability = AbilityType.None, Duration = 0f });
        }

        public static string DisplayName(AbilityType ability)
        {
            switch (ability)
            {
                case AbilityType.Charged: return "CHARGED";
                case AbilityType.HeatResistance: return "HEAT RESISTANCE";
                default: return "NONE";
            }
        }

        private static string MessageFor(AbilityType ability)
        {
            switch (ability)
            {
                case AbilityType.Charged: return "RESIDUAL CHARGE DETECTED. TERMINALS WILL ACCEPT YOU.";
                case AbilityType.HeatResistance: return "THERMAL ADAPTATION ACTIVE. FIRE WILL NOT HOLD YOU.";
                default: return "";
            }
        }

        public static Color ColorFor(AbilityType ability)
        {
            switch (ability)
            {
                case AbilityType.Charged: return new Color(0.45f, 0.75f, 1f);
                case AbilityType.HeatResistance: return new Color(1f, 0.45f, 0.15f);
                default: return Color.white;
            }
        }

        public static Color ColorFor(DeathCause cause)
        {
            switch (cause)
            {
                case DeathCause.Electric: return new Color(0.45f, 0.75f, 1f);
                case DeathCause.Fire: return new Color(1f, 0.45f, 0.15f);
                case DeathCause.Laser: return new Color(1f, 0.15f, 0.25f);
                case DeathCause.Spikes: return new Color(0.85f, 0.85f, 0.9f);
                case DeathCause.Enemy: return new Color(1f, 0.2f, 0.2f);
                default: return new Color(1f, 0.85f, 0.35f);
            }
        }
    }
}
