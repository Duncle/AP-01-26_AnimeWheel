using System;

namespace AnimeWheel.Presentation
{
    // Integrate positive speeds once. Frame rate and stalls cannot change the final bearing.
    internal sealed class SpinMotion
    {
        private readonly double[] distance;
        public double Turns { get; }

        public SpinMotion(int seconds, Random random)
        {
            double ramp = seconds * (0.10 + random.NextDouble() * 0.05);
            bool abrupt = random.NextDouble() < 0.3;
            double brake = abrupt ? Math.Min(seconds * 0.55, 0.5 + 2 * random.NextDouble())
                                  : (seconds - ramp) * (0.6 + 0.4 * random.NextDouble());
            double power = 1.1 + random.NextDouble() * 1.2;
            int samples = Math.Max(100, seconds * 20);
            distance = new double[samples + 1];
            double dt = (double)seconds / samples;
            double start = ramp, end = ramp, from = 1, to = 1;
            for (int i = 1; i <= samples; i++)
            {
                double time = (i - 0.5) * dt;
                double speed;
                if (time < ramp)
                    speed = Smooth(time / ramp);
                else
                {
                    if (time >= end)
                    {
                        start = end;
                        end += 0.13 + random.NextDouble() * 0.48;
                        from = to;
                        to = 0.2 + random.NextDouble() * 0.8;
                    }
                    speed = from + (to - from) * Smooth((time - start) / (end - start));
                    double remaining = (seconds - time) / brake;
                    if (remaining < 1)
                        speed *= abrupt ? Smooth(remaining) : Math.Pow(remaining, power);
                }
                distance[i] = distance[i - 1] + speed * dt;
            }
            Turns = Math.Max(2, Math.Round(distance[samples] * 2.4));
        }

        private static double Smooth(double t) => t * t * (3 - 2 * t);

        public double Distance(double progress)
        {
            if (progress >= 1) return 1;
            double position = Math.Max(0, progress) * (distance.Length - 1);
            int i = (int)position;
            return (distance[i] + (distance[i + 1] - distance[i]) * (position - i)) / distance[^1];
        }
    }
}
