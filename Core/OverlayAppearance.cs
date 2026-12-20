using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace EtsBot;
public sealed record OverlayValues(string Accent,string Text,string Background,string BackgroundRgba,string Font,int Size,int Width,bool Animation);
public static class OverlayAppearance
{
    public static string Color(string? hex,string fallback) =>
        Regex.IsMatch(hex??"", "^#[0-9A-Fa-f]{6}$") ? hex! : fallback;
    public static string[] Fonts => new[]{"Segoe UI","Arial","Verdana","Tahoma","Consolas"};
    public static OverlayValues Values(AdvancedSettings s)
    {
        string bg=Color(s.OverlayBackground,"#151721");
        string rgba=$"rgba({Convert.ToInt32(bg.Substring(1,2),16)},{Convert.ToInt32(bg.Substring(3,2),16)},{Convert.ToInt32(bg.Substring(5,2),16)},{(Math.Clamp(s.OverlayOpacity,0,100)/100d).ToString("0.##",CultureInfo.InvariantCulture)})";
        return new(Color(s.OverlayAccent,"#7C5CFF"),Color(s.OverlayText,"#FFFFFF"),bg,rgba,
            Array.IndexOf(Fonts,s.OverlayFont)>=0?s.OverlayFont:"Segoe UI",Math.Clamp(s.OverlayFontSize,12,40),Math.Clamp(s.OverlayWidth,260,1200),s.OverlayAnimation);
    }
    public static string Css(AdvancedSettings s)
    {
        var v=Values(s);
        return "<style>:root{--a1:"+v.Accent+";--a2:"+v.Accent+";--text:"+v.Text+";--kw:"+v.Accent+";--bg:"+v.BackgroundRgba+"}"+
            "html,body{font-family:'"+v.Font+"',sans-serif!important;color:"+v.Text+"!important;font-size:"+v.Size+"px!important}"+
            "#box,#card,#wrap{max-width:"+v.Width+"px}#box,#card,.row,.card{background:"+v.BackgroundRgba+"}"+
            ".head,.what,.name,.opt,.row{font-size:"+v.Size+"px}.who,.kw{color:"+v.Accent+"}.fill,.cnt,.bar div{background:"+v.Accent+"}"+
            (v.Animation?"":"*{animation:none!important;transition:none!important}")+"</style>";
    }
}
