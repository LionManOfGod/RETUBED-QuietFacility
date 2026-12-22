using System;

namespace QuietFacility
{
    internal sealed class Score
    {
        internal static bool Investigating(bool targetingPlayer, bool investigating, bool heardPlayerShot) =>
            investigating && (targetingPlayer || heardPlayerShot);

        float normalUntil, intenseUntil;
        public float Volume { get; private set; }
        public float Intensity { get; private set; }

        public void Observe(float now, bool alarm, int attackers, bool suspicious)
        {
            if (alarm || attackers >= 4) intenseUntil = now + 2f;
            if (alarm || attackers > 0 || suspicious) normalUntil = now + 4f;
        }

        public void Tick(float now, float dt)
        {
            Volume = now < normalUntil ? Math.Min(1f, Volume + dt) : Math.Max(0f, Volume - dt / 2f);
            Intensity = now < intenseUntil ? Math.Min(1f, Intensity + dt) : Math.Max(0f, Intensity - dt);
        }
    }
}

