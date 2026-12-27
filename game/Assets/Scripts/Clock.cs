using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace Caro5D.Game
{
    /// <summary>
    /// The time that everything on the screen goes by. It is the real one, except in a film: there every picture is the same
    /// step later, however long it took to draw.
    /// </summary>
    public static class Clock
    {
        static float? film;
        static float step;

        public static float Now => film ?? Time.unscaledTime;
        public static float Delta => film != null ? step : Time.unscaledDeltaTime;

        /// <summary>From here on time only goes on with Advance, also for the transitions of the interface.</summary>
        public static void Hold(IPanel panel)
        {
            film = 0;
            // The library has no other way to set its clock.
            var clock = panel.GetType().GetProperty("TimeSinceStartupFunc", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy)
                ?? throw new InvalidOperationException("the interface has no clock to set");
            var read = typeof(Clock).GetMethod(clock.PropertyType.GetMethod("Invoke")!.ReturnType == typeof(double) ? nameof(Seconds) : nameof(Milliseconds), BindingFlags.Static | BindingFlags.NonPublic)!;
            clock.SetValue(panel, Delegate.CreateDelegate(clock.PropertyType, read));
        }

        static double Seconds() => film ?? 0;
        static long Milliseconds() => (long)(1000 * (film ?? 0));

        public static void Advance(float by) => (film, step) = (film + by, by);
    }
}
