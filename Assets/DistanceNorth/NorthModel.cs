using UnityEngine;

namespace DistanceNorth
{
    public readonly struct MixPoint
    {
        public readonly float db, cutoff;
        public MixPoint(float gainDb, float hz) { db = gainDb; cutoff = hz; }
        public float Linear => Mathf.Pow(10f, db / 20f);
    }

    public static class NorthModel
    {
        static readonly float[] Meters = { 10f, 1000f, 100000f, 1000000f, 5000000f, 10000000f };
        static readonly float[] Gain = { 0, -1.5f, -4, -8, -12, -14 };
        static readonly float[] Cutoff = { 15000, 12500, 8500, 5000, 3200, 2550 };

        public static float Heading(float magnetic, float declination, bool reverse)
            => Mathf.Repeat(magnetic + declination + (reverse ? 180f : 0f), 360f);

        // 方位以北为零。朝向 350°、目标 10° 时，应该向右 20°，直接相减会得到 -340°。
        public static float Relative(float yaw, float bearing = 0f) => Mathf.DeltaAngle(yaw, bearing);

        // The same four logarithmic intervals are used in the listening page.
        public static float Distance(float step)
        {
            step = Mathf.Clamp(step, 0f, 4f);
            int i = Mathf.Min((int)step, 3);
            return Meters[i] * Mathf.Pow(Meters[i+1] / Meters[i], step-i);
        }

        public static MixPoint Evaluate(float angle, float meters, bool focus, int layer = 1)
        {
            int i = 0;
            while (i < Meters.Length-2 && meters > Meters[i+1]) i++;
            // 从十米到跨城市的距离跨度很大。用对数距离在相邻档位内插值，
            // 让近处也能听出差异。增益控制响度，低通截止频率控制高频细节。
            float t = Mathf.Clamp01(Mathf.Log(Mathf.Clamp(meters,10f,Meters[Meters.Length-1])/Meters[i]) /
                Mathf.Log(Meters[i+1]/Meters[i]));
            float db = Mathf.Lerp(Gain[i], Gain[i+1], t);
            float hz = Cutoff[i] * Mathf.Pow(Cutoff[i+1] / Cutoff[i], t);
            float a = focus ? Mathf.Abs(Mathf.DeltaAngle(0f,angle)) : 0;
            float s = Mathf.SmoothStep(0, 1, (a-10f)/30f);
            float q = Mathf.SmoothStep(0, 1, (a-40f)/50f);
            // Direction retains attack detail. Air fades more slowly than the body.
            float weight = layer == 0 ? .48f : (layer == 2 ? .65f : 1f);
            float octaves = (1.1f*s + .9f*q) * (layer == 0 ? .28f : weight);
            if (layer == 0) hz = Mathf.Max(6500f, hz);
            return new MixPoint(db - 8f*(s+q)*weight, hz * Mathf.Pow(2f, -octaves));
        }
    }
}
