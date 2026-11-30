namespace CMDS_Coursework;

public class Place
{
    public string name { get; }
    public Queue<Job> tokens { get; } = new();
    public int count => tokens.Count;

    public double timeIntegral { get; private set; }
    public int maxTokens { get; private set; }
    private double lastTime;

    public Place(string name, int initialMarkers = 0)
    {
        this.name = name;
        for (int i = 0; i < initialMarkers; i++)
            tokens.Enqueue(new Job(0));
        maxTokens = initialMarkers;
    }

    public void Add(Job job)
    {
        tokens.Enqueue(job);
        if (tokens.Count > maxTokens)
            maxTokens = tokens.Count;
    }

    public Job Remove() => tokens.Dequeue();

    public void UpdateStats(double currentTime)
    {
        double delta = currentTime - lastTime;
        if (delta > 0)
            timeIntegral += tokens.Count * delta;
        lastTime = currentTime;
    }
    
    public void ResetStats(double currentTime)
    {
        timeIntegral = 0;
        maxTokens = tokens.Count;
        lastTime = currentTime;
    }

    public void Clear() => tokens.Clear();

    public override string ToString() => $"{name}[{tokens.Count}]";
}

public class InArc
{
    public Place place { get; }
    public int weight { get; }
    public bool isInfo { get; }
    public bool isInhibitor { get; }

    public InArc(Place place, int weight = 1, bool isInfo = false, bool isInhibitor = false)
    {
        this.place = place;
        this.weight = weight;
        this.isInfo = isInfo;
        this.isInhibitor = isInhibitor;
    }

    public bool IsSatisfied() => isInhibitor ? place.count == 0 : place.count >= weight;
}

public class OutArc
{
    public Place place { get; }
    public int weight { get; }
    public Func<Dictionary<Place, List<Job>>, double, Job>? tokenMapper { get; }

    public OutArc(Place place, int weight = 1, Func<Dictionary<Place, List<Job>>, double, Job>? tokenMapper = null)
    {
        this.place = place;
        this.weight = weight;
        this.tokenMapper = tokenMapper;
    }
}

public class Transition
{
    public string name { get; }
    public int priority { get; set; }
    public List<InArc> inArcs { get; } = new();
    public List<OutArc> outArcs { get; } = new();

    public Func<Dictionary<Place, List<Job>>, double>? delayFunc { get; set; }
    public Action<Dictionary<Place, List<Job>>, double>? onStart { get; set; }
    public Action<Dictionary<Place, List<Job>>, double>? onFinish { get; set; }

    public int fireCount { get; private set; }
    public double busyTime { get; private set; }
    public int activeCount => buffer.Count;
    private double lastTime;

    private readonly List<(double exitTime, Dictionary<Place, List<Job>> captured)> buffer = new();

    public Transition(string name, int priority = 0)
    {
        this.name = name;
        this.priority = priority;
    }

    public void AddIn(Place place, int weight = 1, bool isInfo = false, bool isInhibitor = false) =>
        inArcs.Add(new InArc(place, weight, isInfo, isInhibitor));

    public void AddOut(Place place, int weight = 1, Func<Dictionary<Place, List<Job>>, double, Job>? tokenMapper = null) =>
        outArcs.Add(new OutArc(place, weight, tokenMapper));

    public bool IsEnabled() => inArcs.Count > 0 && inArcs.All(a => a.IsSatisfied());

    public bool HasDue(double currentTime) =>
        buffer.Any(b => b.exitTime <= currentTime + 1e-12);

    public void Start(double currentTime, Action<string>? log = null)
    {
        var captured = new Dictionary<Place, List<Job>>();
        foreach (var arc in inArcs)
        {
            if (arc.isInfo || arc.isInhibitor) continue;
            if (!captured.TryGetValue(arc.place, out var list))
            {
                list = new List<Job>(arc.weight);
                captured[arc.place] = list;
            }
            for (int i = 0; i < arc.weight; i++)
                list.Add(arc.place.Remove());
        }

        fireCount++;
        onStart?.Invoke(captured, currentTime);

        double delay = delayFunc != null ? Math.Max(0, delayFunc(captured)) : 0;
        if (delay == 0)
        {
            log?.Invoke($"  FIRE  {name} (p={priority}, immediate)");
            Finish(captured, currentTime);
        }
        else
        {
            log?.Invoke($"  START {name} (p={priority}, d={delay:F3} -> {currentTime + delay:F3})");
            buffer.Add((currentTime + delay, captured));
        }
    }

    public double NextExitTime() =>
        buffer.Count == 0 ? double.PositiveInfinity : buffer.Min(b => b.exitTime);

    public int FinishDue(double currentTime, Action<string>? log = null)
    {
        int finished = 0;
        for (int i = buffer.Count - 1; i >= 0; i--)
        {
            if (buffer[i].exitTime <= currentTime + 1e-12)
            {
                var item = buffer[i];
                buffer.RemoveAt(i);
                log?.Invoke($"  DONE  {name}");
                Finish(item.captured, currentTime);
                finished++;
            }
        }
        return finished;
    }

    private void Finish(Dictionary<Place, List<Job>> captured, double currentTime)
    {
        onFinish?.Invoke(captured, currentTime);
        foreach (var arc in outArcs)
        {
            for (int i = 0; i < arc.weight; i++)
            {
                var token = arc.tokenMapper != null ? arc.tokenMapper(captured, currentTime) : new Job(currentTime);
                arc.place.Add(token);
            }
        }
    }

    public void UpdateStats(double currentTime)
    {
        double delta = currentTime - lastTime;
        if (delta > 0 && buffer.Count > 0)
            busyTime += delta;
        lastTime = currentTime;
    }
    
    public void ResetStats(double currentTime)
    {
        fireCount = 0;
        busyTime = 0;
        lastTime = currentTime;
    }

    public override string ToString() => $"{name}(p={priority}, active={buffer.Count})";
}

public class PetriNetSimulator
{
    public List<Place> places { get; } = new();
    public List<Transition> transitions { get; } = new();
    public double clock { get; private set; }
    public int eventCount { get; private set; }

    public bool enableTrace { get; set; }
    public double traceEndTime { get; set; } = double.PositiveInfinity;

    public Action? onWarmupEnd { get; set; }

    public Place AddPlace(string name, int initialMarkers = 0)
    {
        var p = new Place(name, initialMarkers);
        places.Add(p);
        return p;
    }

    public Transition AddTransition(string name, int priority = 0,
        Func<Dictionary<Place, List<Job>>, double>? delayFunc = null)
    {
        var t = new Transition(name, priority) { delayFunc = delayFunc };
        transitions.Add(t);
        return t;
    }

    public Transition AddTransition(string name, Func<double> delayFunc, int priority = 0) =>
        AddTransition(name, priority, _ => delayFunc());

    public void Run(double endTime, double warmupTime = 0, double sampleStep = 0, Action<double>? onSample = null)
    {
        bool warmupPending = warmupTime > 0;
        double nextSample = sampleStep > 0 ? sampleStep : double.PositiveInfinity;

        if (ShouldTrace())
            Console.WriteLine($"t={clock:F3}: INIT");

        FireEnabled();
        LogState();

        double minTime = GetNextEventTime();
        while (minTime <= endTime)
        {
            if (warmupPending && minTime >= warmupTime)
            {
                SampleUpTo(warmupTime, ref nextSample, sampleStep, onSample);
                UpdateAllStats(warmupTime);
                clock = warmupTime;
                ResetAllStats(warmupTime);
                onWarmupEnd?.Invoke();
                warmupPending = false;
            }

            SampleUpTo(minTime, ref nextSample, sampleStep, onSample);
            UpdateAllStats(minTime);
            clock = minTime;

            var due = transitions.Where(t => t.HasDue(clock)).ToList();
            if (ShouldTrace())
            {
                if (due.Count > 1)
                    Console.WriteLine($"t={clock:F3}: simultaneous {{ {string.Join(", ", due.Select(t => t.name))} }}");
                else
                    Console.WriteLine($"t={clock:F3}:");
            }

            Action<string>? log = ShouldTrace() ? Console.WriteLine : null;
            foreach (var t in due)
                eventCount += t.FinishDue(clock, log);

            FireEnabled();
            LogState();

            minTime = GetNextEventTime();
        }

        if (warmupPending && endTime >= warmupTime)
        {
            SampleUpTo(warmupTime, ref nextSample, sampleStep, onSample);
            UpdateAllStats(warmupTime);
            clock = warmupTime;
            ResetAllStats(warmupTime);
            onWarmupEnd?.Invoke();
        }

        SampleUpTo(endTime, ref nextSample, sampleStep, onSample);
        UpdateAllStats(endTime);
        clock = endTime;
    }

    private void SampleUpTo(double limit, ref double nextSample, double sampleStep, Action<double>? onSample)
    {
        if (sampleStep <= 0 || onSample == null) return;
        while (nextSample <= limit + 1e-12)
        {
            double t = Math.Min(nextSample, limit);
            UpdateAllStats(t);
            onSample(t);
            nextSample += sampleStep;
        }
    }

    
    private double GetNextEventTime()
    {
        double minTime = double.PositiveInfinity;
        foreach (var t in transitions)
        {
            double next = t.NextExitTime();
            if (next < minTime) minTime = next;
        }

        return minTime;
    }

    private void FireEnabled()
    {
        Action<string>? log = ShouldTrace() ? Console.WriteLine : null;
        var best = GetBestEnabledTransition();
        while (best != null)
        {
            best.Start(clock, log);
            eventCount++;
            best = GetBestEnabledTransition();
        }
    }

    private Transition? GetBestEnabledTransition()
    {
        Transition? best = null;
        foreach (var t in transitions)
        {
            if (t.IsEnabled() && (best == null || t.priority > best.priority))
                best = t;
        }

        return best;
    }
    
    private void UpdateAllStats(double time)
    {
        foreach (var p in places) p.UpdateStats(time);
        foreach (var t in transitions) t.UpdateStats(time);
    }

    private void ResetAllStats(double time)
    {
        foreach (var p in places) p.ResetStats(time);
        foreach (var t in transitions) t.ResetStats(time);
    }
    
    private bool ShouldTrace() => enableTrace && clock <= traceEndTime + 1e-12;

    private void LogState()
    {
        if (!ShouldTrace()) return;
        string pState = string.Join(", ", places.Where(p => p.count > 0).Select(p => $"{p.name}={p.count}"));
        string tState = string.Join(", ",
            transitions.Where(t => t.activeCount > 0).Select(t => $"{t.name}={t.activeCount}"));
        Console.WriteLine(
            $"  state: {(pState.Length > 0 ? pState : "none")} | active: {(tState.Length > 0 ? tState : "none")}");
    }

    public string GetMarking() =>
        string.Join(", ", places.Where(p => p.count > 0).Select(p => $"{p.name}={p.count}"));
}