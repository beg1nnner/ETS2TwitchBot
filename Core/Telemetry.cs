using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace EtsBot;

public sealed record TruckSnapshot(bool Connected, bool Paused, double? Speed, double? FuelPercent, double? Damage,
    bool? EngineOn, double? DistanceKm, string Cargo, string Destination, double? Odometer, DateTime Seen)
{
    public static TruckSnapshot Offline { get; } = new(false, false, null, null, null, null, null, "", "", null, DateTime.MinValue);
    public bool Live => Connected && DateTime.UtcNow - Seen < TimeSpan.FromSeconds(5);
    public string Format(double? n, string unit) => n is double d ? $"{d:0.#}{unit}" : "—";
    public string Fuel => Format(FuelPercent, "%");
    public string SpeedText => Format(Speed, " км/ч");
    public string Route => (Destination.Length > 0 ? Destination + " · " : "") + Format(DistanceKm, " км");
}

/// <summary>Читает совместимый локальный REST API, ничего не пишет в игру.</summary>
public sealed class TelemetryService : IDisposable
{
    private readonly AdvancedSettings _settings;
    private readonly CancellationTokenSource _stop = new();
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(2) };
    private Task? _loop;
    private TruckSnapshot _current = TruckSnapshot.Offline;
    public TruckSnapshot Current => Volatile.Read(ref _current);
    public string Status { get; private set; } = "Телеметрия выключена";
    public event Action<TruckSnapshot>? Updated;
    public TelemetryService(AdvancedSettings settings) { _settings = settings; }
    public void Start() { if (_loop == null) _loop = Task.Run(RunAsync); }
    public static bool LocalUri(string? address, out Uri? uri) =>
        Uri.TryCreate(address, UriKind.Absolute, out uri) && uri.IsLoopback &&
        (uri.Scheme == "http" || uri.Scheme == "https") && string.IsNullOrEmpty(uri.UserInfo);
    private void Publish(TruckSnapshot t, string status)
    {
        Volatile.Write(ref _current, t); Status = status;
        try { Updated?.Invoke(t); } catch (Exception ex) { Log.Warn("Телеметрия", ex.Message); }
    }
    private async Task RunAsync()
    {
        var ct = _stop.Token;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (!_settings.TelemetryEnabled) Publish(TruckSnapshot.Offline, "Телеметрия выключена");
                else if (!LocalUri(_settings.TelemetryUrl, out var uri)) Publish(TruckSnapshot.Offline, "Нужен локальный HTTP-адрес");
                else
                {
                    try
                    {
                        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                        request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
                        using var response = await _http.SendAsync(request, ct);
                        response.EnsureSuccessStatusCode();
                        var json = await response.Content.ReadAsStringAsync(ct);
                        var t = Parse(json);
                        Publish(t, t.Connected ? (t.Paused ? "Игра на паузе" : "ETS2 подключена") : "Сервер доступен, игра не подключена");
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                    catch { Publish(TruckSnapshot.Offline, "Нет данных от локального сервера"); }
                }
                await Task.Delay(750, ct);
            }
        }
        catch (OperationCanceledException) { }
    }
    public static TruckSnapshot Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var game = Get(root,"game"); var truck = Get(root,"truck"); var job = Get(root,"job"); var nav = Get(root,"navigation"); var trailer = Get(root,"trailer");
        bool connected = Bool(game,"connected") == true;
        var name = Str(game,"gameName");
        if (!connected || (name.Length > 0 && !name.Equals("ETS2", StringComparison.OrdinalIgnoreCase))) return TruckSnapshot.Offline;
        var capacity = Num(truck,"fuelCapacity"); var fuel = Num(truck,"fuel");
        var damage = new[] { "wearEngine","wearTransmission","wearCabin","wearChassis","wearWheels" }
            .Select(k => Num(truck,k)).Where(n => n.HasValue).Select(n => n!.Value).ToArray();
        var cargo = Str(trailer,"name");
        if (cargo.Length == 0) cargo = Str(job,"cargo");
        return new TruckSnapshot(true, Bool(game,"paused") == true, Num(truck,"speed"),
            capacity > 0 && fuel.HasValue ? Math.Clamp(fuel.Value / capacity.Value * 100,0,100) : null,
            damage.Length > 0 ? Math.Clamp(damage.Max()*100,0,100) : null, Bool(truck,"engineOn"),
            Num(nav,"estimatedDistance") / 1000, cargo, Str(job,"destinationCity"), Num(truck,"odometer"), DateTime.UtcNow);
    }
    private static JsonElement Get(JsonElement p, string key) => p.ValueKind == JsonValueKind.Object && p.TryGetProperty(key,out var v) ? v : default;
    private static string Str(JsonElement p, string key) => Get(p,key) is var v && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static bool? Bool(JsonElement p, string key) => Get(p,key).ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null };
    private static double? Num(JsonElement p, string key)
    { var v=Get(p,key); return v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d) ? d : null; }
    public void Dispose() { _stop.Cancel(); _http.Dispose(); }
}

/// <summary>События и достижения текущего сеанса; никаких автоматических действий в игре.</summary>
public sealed record RideSummary(double Distance,double MaxSpeed,int Arrivals,int TasksCompleted,string Achievements);
public sealed class RideProgress
{
    private readonly object _gate = new();
    private TruckSnapshot _previous = TruckSnapshot.Offline;
    private readonly HashSet<string> _achievements = new();
    private double _distance, _taskBase, _maxSpeed;
    private int _arrivals, _completed;
    private bool _arrival, _taskDone;
    private string _task = "";
    public event Action<string>? Notice;
    public string TaskText { get { lock(_gate) return _task.Length == 0 ? "Нет задания" : _task + (_taskDone ? " · выполнено" : ""); } }
    public string Achievements { get { lock(_gate) return _achievements.Count == 0 ? "Пока нет" : string.Join(" · ",_achievements); } }
    public double Distance { get { lock(_gate) return _distance; } }
    public string LastNotice { get; private set; } = "";
    public DateTime NoticeAt { get; private set; }
    public RideSummary Summary()
    {
        lock(_gate) return new(_distance,_maxSpeed,_arrivals,_completed,Achievements);
    }
    public void Reset()
    {
        lock(_gate) { _previous=TruckSnapshot.Offline;_achievements.Clear();_distance=0;_maxSpeed=0;_taskBase=0;
            _arrivals=0;_completed=0;_arrival=false;_taskDone=false;_task="";LastNotice="";NoticeAt=DateTime.MinValue; }
    }
    public static string[] Tasks => new[]{"Проехать 10 км","Остановиться и заглушить двигатель","Доехать до выбранного пункта"};
    public void SetTask(int n)
    {
        if (n < 0 || n >= Tasks.Length) return;
        lock(_gate) { _task = Tasks[n]; _taskBase = _distance; _taskDone = false; }
        Publish("Задание: " + Tasks[n]);
    }
    private void Publish(string message) { LastNotice = message; NoticeAt = DateTime.UtcNow; Notice?.Invoke(message); }
    public void Observe(TruckSnapshot t)
    {
        if (!t.Live) { lock(_gate) _previous = TruckSnapshot.Offline; return; }
        if (t.Paused) { lock(_gate) _previous = t; return; }
        var events = new List<string>();
        lock(_gate)
        {
            _maxSpeed=Math.Max(_maxSpeed,Math.Abs(t.Speed??0));
            if (_previous.Live && _previous.Odometer.HasValue && t.Odometer.HasValue)
            {
                double d = t.Odometer.Value - _previous.Odometer.Value;
                if (d > 0 && d < 5) _distance += d;
            }
            if (_previous.Destination != t.Destination && t.Destination.Length > 0) _arrival = false;
            if (!_arrival && t.Destination.Length > 0 && t.DistanceKm is > 0 and <= 0.15 && Math.Abs(t.Speed ?? 999) < 1)
            { _arrival = true; _arrivals++; events.Add("Прибытие: " + t.Destination); }
            if (_arrival && _previous.Live && _previous.Destination.Length > 0 && t.Destination.Length == 0)
            { events.Add("Заказ закрыт"); _arrival = false; }
            void Earn(string a) { if (_achievements.Add(a)) events.Add("Достижение: " + a); }
            if (_distance >= 10) Earn("Первые 10 км");
            if (_distance >= 100) Earn("Дальнобойщик: 100 км");
            if (_arrival) Earn("На месте");
            if (!_taskDone && ((_task == Tasks[0] && _distance - _taskBase >= 10) ||
                (_task == Tasks[1] && t.EngineOn == false && Math.Abs(t.Speed ?? 999) < 1) ||
                (_task == Tasks[2] && _arrival)))
            { _taskDone = true; _completed++; events.Add("Задание выполнено: " + _task); Earn("Задание выполнено"); }
            _previous = t;
        }
        foreach(var e in events) Publish(e);
    }
}
