namespace CMDS_Coursework;

public static class Rand
{
    private static Random rng = new(42);
    public static bool deterministic { get; set; }

    public static void Seed(int value) => rng = new Random(value);

    public static double Exponential(double mean) =>
        deterministic ? mean : -mean * Math.Log(1.0 - rng.NextDouble());

    public static double Normal(double mean, double std)
    {
        if (deterministic) return Math.Max(0.001, mean);
        double u1 = 1.0 - rng.NextDouble();
        double u2 = 1.0 - rng.NextDouble();
        double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        return Math.Max(0.001, mean + std * z);
    }

    public static double Uniform(double a, double b) =>
        deterministic ? (a + b) / 2.0 : a + (b - a) * rng.NextDouble();
}