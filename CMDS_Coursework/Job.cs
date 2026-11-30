namespace CMDS_Coursework;

public class Job
{
    private static int _counter;

    public int id { get; }
    public double arrivalTime { get; }
    public double remainingWork { get; set; } = -1;
    public double lastStartTime { get; set; }
    public double completionTime { get; set; }

    public Job(double arrivalTime)
    {
        id = _counter++;
        this.arrivalTime = arrivalTime;
    }

    public static void ResetCounter() => _counter = 0;

    public override string ToString() => $"Job#{id}(arr={arrivalTime:F3})";
}