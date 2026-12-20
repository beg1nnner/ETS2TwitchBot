using System;
using System.Collections.Generic;
using System.Linq;

namespace EtsBot;
public sealed record RoutePollSnapshot(bool Active,string[] Cities,int[] Votes,int Remaining,string Result);
public sealed class RoutePoll
{
    private readonly object _gate=new();
    private readonly Dictionary<string,int> _votes=new(StringComparer.Ordinal);
    private string[] _cities=Array.Empty<string>();
    private DateTime _end=DateTime.MinValue;
    private string _result="";
    public bool Start(IEnumerable<string> cities,int seconds)
    {
        var list=cities.Select(x=>x.Trim()).Where(x=>x.Length is > 0 and <= 60).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToArray();
        lock(_gate)
        {
            if(list.Length<2 || _end>DateTime.UtcNow) return false;
            _cities=list; _votes.Clear(); _result=""; _end=DateTime.UtcNow.AddSeconds(Math.Clamp(seconds,10,300)); return true;
        }
    }
    public bool Cast(string id,int choice)
    {
        lock(_gate) { if(string.IsNullOrEmpty(id)||_end<=DateTime.UtcNow||choice<1||choice>_cities.Length)return false; _votes[id]=choice-1; return true; }
    }
    private int[] Counts() { var c=new int[_cities.Length]; foreach(int i in _votes.Values)c[i]++;return c; }
    public RoutePollSnapshot Snapshot()
    {
        lock(_gate) return new(_end>DateTime.UtcNow,_cities.ToArray(),Counts(),_end>DateTime.UtcNow?(int)Math.Ceiling((_end-DateTime.UtcNow).TotalSeconds):0,_result);
    }
    public string? Finish()
    {
        lock(_gate)
        {
            if(_end==DateTime.MinValue || _end>DateTime.UtcNow)return null;
            _end=DateTime.MinValue; var n=Counts();
            if(n.Sum()==0) return _result="Голосов нет";
            int max=n.Max(); var winners=_cities.Where((_,i)=>n[i]==max);
            return _result=(n.Count(x=>x==max)>1?"Ничья: ":"Чат выбрал: ")+string.Join(", ",winners);
        }
    }
    public void Cancel() { lock(_gate) { _end=DateTime.MinValue; _result="Голосование отменено"; } }
}
