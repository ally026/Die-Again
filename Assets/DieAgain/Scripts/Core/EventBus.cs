using System;
using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: EventBus (Observer).
    /// Lets objects subscribe and unsubscribe to game events, raises them,
    /// and keeps senders and listeners from needing direct references to each other.
    /// Events are plain structs defined in GameEvents.cs.
    /// </summary>
    public static class EventBus
    {
        private static readonly Dictionary<Type, Delegate> Handlers = new Dictionary<Type, Delegate>();

        public static void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            var type = typeof(T);
            Handlers[type] = Handlers.TryGetValue(type, out var existing)
                ? Delegate.Combine(existing, handler)
                : handler;
        }

        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            var type = typeof(T);
            if (!Handlers.TryGetValue(type, out var existing)) return;
            var remaining = Delegate.Remove(existing, handler);
            if (remaining == null) Handlers.Remove(type);
            else Handlers[type] = remaining;
        }

        public static void Raise<T>(T evt) where T : struct
        {
            if (!Handlers.TryGetValue(typeof(T), out var d)) return;
            // Delegates are immutable, so subscribers changing the list mid-raise is safe.
            foreach (var single in d.GetInvocationList())
            {
                try
                {
                    ((Action<T>)single).Invoke(evt);
                }
                catch (Exception ex)
                {
                    // One broken listener must not stop the rest from hearing the event.
                    Debug.LogException(ex);
                }
            }
        }

        public static void Clear() => Handlers.Clear();

        // Keeps the bus clean when "Enter Play Mode Options" skips domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();
    }
}
