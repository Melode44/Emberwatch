namespace Emberwatch.Sim
{
    /// <summary>Der Weg der Gegner als Strecke: Position aus zurückgelegter Distanz.</summary>
    public class PathTrack
    {
        readonly Vec2[] pts;
        readonly float[] segStart, segLen;
        public float Length { get; }

        public PathTrack(Vec2[] points)
        {
            pts = points;
            segStart = new float[points.Length - 1];
            segLen = new float[points.Length - 1];
            float s = 0;
            for (int i = 0; i < points.Length - 1; i++)
            {
                segStart[i] = s;
                segLen[i] = Vec2.Dist(points[i], points[i + 1]);
                s += segLen[i];
            }
            Length = s;
        }

        public Vec2 PosAt(float d)
        {
            if (d < 0) d = 0;
            if (d > Length) d = Length;
            for (int i = 0; i < segLen.Length; i++)
            {
                if (d <= segStart[i] + segLen[i])
                {
                    float t = (d - segStart[i]) / segLen[i];
                    return pts[i] + (pts[i + 1] - pts[i]) * t;
                }
            }
            return pts[pts.Length - 1];
        }
    }
}
