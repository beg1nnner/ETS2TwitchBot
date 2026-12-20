using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace EtsBot;
public partial class MainWindow
{
    private PanicHotkey? _pauseHotkey, _startHotkey, _modeHotkey;
    private readonly MediaPlayer _eventSound=new();
    private void InitializeAdvanced()
    {
        ApplyAppearance();
        _overlay.Bot=_bot;
        _bot.Ride.Notice+=_=>UI(()=>{if(_s.Advanced.PlayGameSound) PlayEventSound();});
        _bot.StartTelemetry();
        _eventSound.MediaFailed+=(_,e)=>ShowToast("Не удалось воспроизвести звук: "+e.ErrorException.Message,true);
        var view=CollectionViewSource.GetDefaultView(_s.Rewards);
        view.Filter=o=> o is RewardDef r && (RewardSearch.Text.Length==0||r.Title.Contains(RewardSearch.Text,StringComparison.OrdinalIgnoreCase)||r.Prompt.Contains(RewardSearch.Text,StringComparison.OrdinalIgnoreCase)) &&
            (RewardCategory.Text.Length==0||(r.Category??"").Contains(RewardCategory.Text,StringComparison.OrdinalIgnoreCase));
        CollectionViewSource.GetDefaultView(_entries).Filter=o=>o is LogEntry e &&
            (LogLevelBox.SelectedIndex<=0||LogLevelBox.SelectedItem is ComboBoxItem item&&item.Tag?.ToString()==e.Level.ToString()) &&
            (string.IsNullOrWhiteSpace(LogSearch.Text)|| (e.Source+" "+e.Message).Contains(LogSearch.Text,StringComparison.OrdinalIgnoreCase));
        RefreshAdvancedStatus();
    }
    private void Advanced_Loaded()
    {
        _pauseHotkey=new PanicHotkey(this,()=>UI(TogglePause),0x4E58);
        _startHotkey=new PanicHotkey(this,()=>UI(()=>{if(StartBtn.IsEnabled)StartStop_Click(StartBtn,new RoutedEventArgs());}),0x4E59);
        _modeHotkey=new PanicHotkey(this,()=>UI(CycleMode),0x4E5A);
        ApplyExtraHotkeys();
        if(_s.Advanced.CheckUpdatesOnLaunch&&_s.Advanced.UpdateRepository.Length>0) _=CheckUpdatesOnLaunchAsync();
    }
    private async Task CheckUpdatesOnLaunchAsync()
    {
        var r=await UpdateCheck.CheckAsync(_s.Advanced.UpdateRepository);
        if(r.Url!=null) ShowToast(r.Message+" — открой «Расширения» → «Профили и обновления»");
        Log.Info("Обновления",r.Message);
    }
    private void ApplyExtraHotkeys()
    {
        void Register(PanicHotkey? key,string shortcut,string name)
        {if(key!=null&&!key.Register(shortcut,out string error))Log.Warn("Горячие клавиши",name+": "+error);}
        Register(_pauseHotkey,_s.Advanced.PauseHotkey,"Пауза");
        Register(_startHotkey,_s.Advanced.StartHotkey,"Запуск");
        Register(_modeHotkey,_s.Advanced.ModeHotkey,"Режим");
    }
    private void CycleMode()
    {
        string[] modes={"Спокойный","Обычный","Хаос"};_s.Advanced.Mode=modes[(Array.IndexOf(modes,_s.Advanced.Mode)+1)%3];_s.Save();RefreshAdvancedStatus();ShowToast("Режим: "+_s.Advanced.Mode);
    }
    private void TogglePause()
    {
        bool paused=!_bot.Runner.IsPaused;_bot.Runner.SetPaused(paused);RefreshAdvancedStatus();
        ShowToast(paused?"Пауза: текущее действие остановлено, очередь сохранена":"Выполнение очереди возобновлено");
    }
    private void Pause_Click(object sender,RoutedEventArgs e)=>TogglePause();
    private async void RemoveQueued_Click(object sender,RoutedEventArgs e)
    {
        if(QueueList.SelectedItem is QueuedAction a)
        { if(await _bot.Runner.RemoveAsync(a.Id))ShowToast("Действие удалено из очереди"); }
        else ShowToast("Выбери действие из очереди",true);
    }
    private void RefreshAdvancedStatus()
    {
        var t=_bot.Telemetry.Current;
        TelemetryText.Text=t.Live
            ?$"{t.SpeedText}  •  топливо {t.Fuel}  •  износ {t.Format(t.Damage,"%")}  •  двигатель {(t.EngineOn==true?"вкл":t.EngineOn==false?"выкл":"—")}  •  {t.Route}"
            :_bot.Telemetry.Status;
        PauseBtn.Content=_bot.Runner.IsPaused?"▶ Продолжить":"Ⅱ Пауза";
        ModeText.Text="Режим: "+_s.Advanced.Mode;
    }
    private void Advanced_Click(object sender,RoutedEventArgs e)
    {
        var w=new AdvancedWindow(_s,_bot,_overlay,()=>{ApplyAppearance();ApplyExtraHotkeys();RefreshAdvancedStatus();},PlayEventSound,ImportProfileAsync){Owner=this};
        w.ShowDialog();
    }
    private void RewardFilter_Changed(object sender,TextChangedEventArgs e)
    { if(_ready)CollectionViewSource.GetDefaultView(_s.Rewards).Refresh(); }
    private void LogFilter_Changed(object sender,RoutedEventArgs e)
    { if(_ready)CollectionViewSource.GetDefaultView(_entries).Refresh(); }
    private void Builder_Click(object sender,RoutedEventArgs e)
    {
        if(RewardList.SelectedItem is not RewardDef r)return;
        var w=new ActionBuilderWindow(_s,r.Steps){Owner=this};
        if(w.ShowDialog()==true){r.Steps=w.Result;_s.Save();}
    }
    private void CaptureKey_Click(object sender,RoutedEventArgs e)
    {
        if(sender is Button b && b.Parent is Grid grid && grid.Children.OfType<TextBox>().FirstOrDefault() is TextBox box)
        {box.Tag="capture";box.Focus();box.SelectAll();ShowToast("Нажми нужную клавишу");}
    }
    private void KeyCapture_Lost(object sender,KeyboardFocusChangedEventArgs e)
    { if(sender is TextBox box)box.Tag=null; }
    private void KeyCapture(object sender,KeyEventArgs e)
    {
        if(sender is not TextBox box||box.DataContext is not KeyBinding bind||box.Tag as string!="capture")return;
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        string name=key.ToString().ToLowerInvariant();
        if(name.Length==2&&name[0]=='d'&&char.IsDigit(name[1]))name=name[1..];
        name=name switch
        {
            "escape"=>"esc","return"=>"enter","back"=>"backspace","leftctrl"=>"ctrl","rightctrl"=>"rctrl",
            "leftshift"=>"shift","rightshift"=>"rshift","leftalt"=>"alt","rightalt"=>"ralt",
            "oemminus"=>"-","oemplus"=>"=","oemopenbrackets"=>"[","oem6"=>"]","oem5"=>"\\","oem1"=>";","oem7"=>"'","oem3"=>"`",
            "oemcomma"=>",","oemperiod"=>".","oem2"=>"/",_=>name
        };
        box.Tag=null;
        if(KeySender.IsKnownKey(name)){bind.Key=name;box.Text=name;box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();_s.Save();}
        else ShowToast("Эта клавиша не поддерживается",true);
        e.Handled=true;
    }
    internal static bool IsLocalSound(string path)
    {
        try{return !string.IsNullOrWhiteSpace(path)&&Path.IsPathFullyQualified(path)&&!path.StartsWith("\\",StringComparison.Ordinal)
            && new[]{".mp3",".wav"}.Contains(Path.GetExtension(path).ToLowerInvariant())&&File.Exists(path);}
        catch{return false;}
    }
    private void PlayEventSound()
    {
        try
        {
            string path=_s.Advanced.SoundFile;
            if(!IsLocalSound(path)){ShowToast("Выбери локальный MP3 или WAV",true);return;}
            _eventSound.Stop();_eventSound.Close();_eventSound.Open(new Uri(Path.GetFullPath(path)));_eventSound.Volume=Math.Clamp(_s.Advanced.SoundVolume,0,100)/100d;_eventSound.Play();
        }
        catch(Exception ex){ShowToast("Звук: "+ex.Message,true);}
    }
    private void ApplyAppearance()
    {
        bool light=_s.Advanced.Theme=="Светлая";
        string accent=_s.Advanced.Theme=="Пользовательская"?OverlayAppearance.Color(_s.Advanced.ThemeAccent,"#7C5CFF"):light?"#5237C5":"#7C5CFF";
        var palette=new Dictionary<string,string>
        {
            ["BgBrush"]=light?"#F1F4F8":"#0D0E13",["SurfaceBrush"]=light?"#FFFFFF":"#151721",
            ["Surface2Brush"]=light?"#E8ECF3":"#1C1F2B",["Surface3Brush"]=light?"#D6DEEB":"#262A3A",
            ["BorderBrush2"]=light?"#C4CCDB":"#2A2E3E",["TextBrush"]=light?"#1D2739":"#E8EAF2",
            ["MutedBrush"]=light?"#51617A":"#8A90A8",["AccentBrush"]=accent,
            ["GreenBrush"]=light?"#087E55":"#3DDC97",["RedBrush"]=light?"#BD2544":"#FF5470",
            ["YellowBrush"]=light?"#996600":"#FFC857",["CyanBrush"]=light?"#006D87":"#00D1FF"
        };
        foreach(var kv in palette)Application.Current.Resources[kv.Key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(kv.Value));
        Application.Current.Resources["AccentGradient"]=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(accent),Color.FromRgb(0,184,230),45);
    }
    private void CloseAdvanced()
    {
        _bot.DisposeTelemetry();_pauseHotkey?.Dispose();_startHotkey?.Dispose();_modeHotkey?.Dispose();_eventSound.Close();
    }
}
