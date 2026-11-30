namespace CMDS_Coursework;

public static class ModifiedModel
{
    public static SimulationResults Run(
        double endTime,
        int seed = 42,
        double arrivalMean = 1.0,
        double setupMin = 0.2,
        double setupMax = 0.5,
        double procMean = 0.5,
        double procStd = 0.1,
        double breakdownMean = 20.0,
        double breakdownStd = 2.0,
        double repairPhaseMean = 0.75,
        double pauseMean = 100.0,
        double pauseDuration = 3.0,
        int queueThreshold = 3,
        bool deterministic = false,
        bool trace = false,
        double traceLimit = double.PositiveInfinity,
        double warmupTime = 0,
        double sampleStep = 0,
        Action<double, double>? onSample = null)
    {
        Rand.deterministic = deterministic;
        Rand.Seed(seed);
        Job.ResetCounter();

        var sim = new PetriNetSimulator
        {
            enableTrace = trace,
            traceEndTime = traceLimit
        };

        // Places (P1-P19 without P3)
        var p1 = sim.AddPlace("P1_JobGen", 1);
        var p2 = sim.AddPlace("P2_Queue");
        var p4 = sim.AddPlace("P4_Done");
        var p5 = sim.AddPlace("P5_MachineFree", 1);
        var p6 = sim.AddPlace("P6_StartExec");
        var p7 = sim.AddPlace("P7_Executing");
        var p8 = sim.AddPlace("P8_BreakdownGen", 1);
        var p9 = sim.AddPlace("P9_Breakdown");
        var p10 = sim.AddPlace("P10_Repair1");
        var p11 = sim.AddPlace("P11_Repair2");
        var p12 = sim.AddPlace("P12_Repair3");
        var p13 = sim.AddPlace("P13_ExecFinished");
        var p14 = sim.AddPlace("P14_PauseGen", 1);
        var p15 = sim.AddPlace("P15_Pause");
        var p16 = sim.AddPlace("P16_RepairAllowed", 1);
        var p17 = sim.AddPlace("P17_RepairEnd");
        var p18 = sim.AddPlace("P18_Subcontractor");
        var p19 = sim.AddPlace("P19_MachineBroken");

        // Transitions (T1-T17 without T3)
        var t1 = sim.AddTransition("T1_CreateJob", () => Rand.Exponential(arrivalMean));
        var t2 = sim.AddTransition("T2_CompleteExec", priority: 1);
        var t4 = sim.AddTransition("T4_Setup", () => Rand.Uniform(setupMin, setupMax));
        var t5 = sim.AddTransition("T5_ExecuteJob", () => Rand.Normal(procMean, procStd));
        var t6 = sim.AddTransition("T6_CreateBreakdown", () => Rand.Normal(breakdownMean, breakdownStd));
        var t7 = sim.AddTransition("T7_IdleBreakdown", priority: 1);
        var t8 = sim.AddTransition("T8_InterruptExec", priority: 1);
        var t9 = sim.AddTransition("T9_RepairPhase1", () => Rand.Exponential(repairPhaseMean));
        var t10 = sim.AddTransition("T10_RepairPhase2", () => Rand.Exponential(repairPhaseMean));
        var t11 = sim.AddTransition("T11_RepairPhase3", () => Rand.Exponential(repairPhaseMean));
        var t12 = sim.AddTransition("T12_CancelFinish");
        var t13 = sim.AddTransition("T13_PauseRepair", () => pauseDuration);
        var t14 = sim.AddTransition("T14_SkipPause", priority: 1);
        var t15 = sim.AddTransition("T15_SendToSubcontractor");
        var t16 = sim.AddTransition("T16_FinishRepair");
        var t17 = sim.AddTransition("T17_CreatePause", () => Rand.Exponential(pauseMean));

        int arrivals = 0;

        t1.AddIn(p1);
        t1.AddOut(p1);
        t1.AddOut(p2);
        t1.onFinish = (_, _) => arrivals++;

        t4.AddIn(p2);
        t4.AddIn(p5);
        t4.AddOut(p6, tokenMapper: (cap, _) => cap[p2][0]);
        t4.AddOut(p7, tokenMapper: (cap, _) => cap[p2][0]);

        t5.AddIn(p6);
        t5.AddOut(p13, tokenMapper: (cap, _) => cap[p6][0]);

        t2.AddIn(p7);
        t2.AddIn(p13);
        t2.onFinish = (cap, time) => cap[p7][0].completionTime = time;
        t2.AddOut(p4, tokenMapper: (cap, _) => cap[p7][0]);
        t2.AddOut(p5);

        t12.AddIn(p13);

        t6.AddIn(p8);
        t6.AddOut(p8);
        t6.AddOut(p9);

        t7.AddIn(p5);
        t7.AddIn(p9);
        t7.AddOut(p10);
        t7.AddOut(p19);

        t8.AddIn(p7);
        t8.AddIn(p9);
        t8.AddOut(p10);
        t8.AddOut(p18, tokenMapper: (cap, _) => cap[p7][0]);
        t8.AddOut(p19);

        t15.AddIn(p2);
        t15.AddIn(p2, weight: queueThreshold + 1, isInfo: true);
        t15.AddIn(p19, isInfo: true);
        t15.AddOut(p18, tokenMapper: (cap, _) => cap[p2][0]);

        t9.AddIn(p10);
        t9.AddIn(p16, isInfo: true);
        t9.AddOut(p11);

        t10.AddIn(p11);
        t10.AddIn(p16, isInfo: true);
        t10.AddOut(p12);

        t11.AddIn(p12);
        t11.AddIn(p16, isInfo: true);
        t11.AddOut(p17);

        t16.AddIn(p17);
        t16.AddIn(p19);
        t16.AddIn(p16, isInfo: true);
        t16.AddOut(p5);

        t17.AddIn(p14);
        t17.AddOut(p14);
        t17.AddOut(p15);

        t13.AddIn(p15);
        t13.AddIn(p16);
        t13.AddOut(p16);

        t14.AddIn(p15);
        t14.AddIn(p19, isInhibitor: true);
        
        int inSystemAtWarmup = 0;
        sim.onWarmupEnd = () =>
        {
            arrivals = 0;
            inSystemAtWarmup = p2.count + p7.count + t4.activeCount;
            p4.Clear();
            p18.Clear();
        };

        Action<double>? sampler = onSample == null
            ? null
            : t => onSample(t, (t4.busyTime + p7.timeIntegral) / t);

        sim.Run(endTime, warmupTime, sampleStep, sampler);

        double statTime = endTime - warmupTime;
        var res = CollectStats(statTime, arrivals, p2, p4, p5, p7, p18, p19, t4, t7, t8, t13, sim.eventCount);
        res.inSystemAtWarmup = inSystemAtWarmup;
        return res;
    }

    private static SimulationResults CollectStats(
        double endTime,
        int arrivals,
        Place p2, Place p4, Place p5, Place p7, Place p18, Place p19,
        Transition t4, Transition t7, Transition t8, Transition t13,
        int eventCount)
    {
        var responseTimes = p4.tokens.Select(j => j.completionTime - j.arrivalTime).ToList();
        double avgResp = responseTimes.Count > 0 ? responseTimes.Average() : 0;
        double stdResp = responseTimes.Count > 1
            ? Math.Sqrt(responseTimes.Sum(x => (x - avgResp) * (x - avgResp)) / (responseTimes.Count - 1))
            : 0;

        double workTime = t4.busyTime + p7.timeIntegral;

        return new SimulationResults
        {
            totalArrivals = arrivals,
            totalCompleted = p4.count,
            totalBreakdowns = t7.fireCount + t8.fireCount,
            totalToSubcontractor = p18.count,
            totalRepairInterruptions = t13.fireCount,
            inSystemAtEnd = p2.count + p7.count + t4.activeCount,
            machineUtilization = workTime / endTime,
            repairTimeFraction = p19.timeIntegral / endTime,
            idleFraction = p5.timeIntegral / endTime,
            averageQueueLength = p2.timeIntegral / endTime,
            maxQueueLength = p2.maxTokens,
            averageResponseTime = avgResp,
            responseTimeStdDev = stdResp,
            throughput = p4.count / endTime,
            eventCount = eventCount
        };
    }
}