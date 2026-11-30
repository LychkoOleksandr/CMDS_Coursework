namespace CMDS_Coursework;

public class SimulationResults
{
    public int totalArrivals { get; set; }
    public int totalCompleted { get; set; }
    public int totalBreakdowns { get; set; }
    public int totalToSubcontractor { get; set; }
    public int totalRepairInterruptions { get; set; }
    public int inSystemAtEnd { get; set; }
    public int inSystemAtWarmup { get; set; }

    public double machineUtilization { get; set; }
    public double repairTimeFraction { get; set; }
    public double idleFraction { get; set; }

    public double averageQueueLength { get; set; }
    public int maxQueueLength { get; set; }

    public double averageResponseTime { get; set; }
    public double responseTimeStdDev { get; set; }

    public double throughput { get; set; }
    public int eventCount { get; set; }

    public bool tokenBalanceOk =>
        inSystemAtWarmup + totalArrivals == totalCompleted + totalToSubcontractor + inSystemAtEnd;

    public double timeSum =>
        machineUtilization + repairTimeFraction + idleFraction;

    public bool timeBalanceOk =>
        Math.Abs(timeSum - 1.0) < 1e-6;
}