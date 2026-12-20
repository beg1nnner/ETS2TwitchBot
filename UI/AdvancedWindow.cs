using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace EtsBot;

/// <summary>Расширенные настройки, оформление и интерактивы ETS2.</summary>
public sealed class AdvancedWindow : Window
{
    private readonly AppSettings _settings;
    private readonly BotService _bot;
    private readonly OverlayServer _overlay;
    private readonly Action _apply;
    private readonly Action _soundPreview;
    private readonly Func<string, System.Threading.Tasks.Task> _loadProfile;
    private readonly List<Action> _commit = new();
    private readonly List<Action> _validate = new();
    private readonly TextBlock _telemetry = new();
    private readonly TextBlock _ride = new();
    private readonly TextBlock _poll = new();
    private readonly TextBlock _feedback = new() { TextWrapping=TextWrapping.Wrap, Margin=new Thickness(10) };
    private readonly DispatcherTimer _timer = new(){Interval=TimeSpan.FromSeconds(1)};
    private AdvancedSettings A=>_settings.Advanced;
    public AdvancedWindow(AppSettings s,BotService bot,OverlayServer overlay,Action apply,Action soundPreview,Func<string,System.Threading.Tasks.Task> loadProfile)
    {
        _settings=s;_bot=bot;_overlay=overlay;_apply=apply;_soundPreview=soundPreview;_loadProfile=loadProfile;
        Title="ETS2 Twitch Bot · Расширения";Width=760;Height=690;MinWidth=650;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"BgBrush");SetResourceReference(ForegroundProperty,"TextBrush");
        var root=new DockPanel{Margin=new Thickness(15)};
        var footer=new DockPanel{LastChildFill=true};
        var save=Btn("Применить",()=>{if(Commit())_feedback.Text="Настройки сохранены";});
        DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);
        var close=Btn("Закрыть",Close);DockPanel.SetDock(close,Dock.Right);footer.Children.Add(close);
        footer.Children.Add(_feedback);DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var tabs=new TabControl();root.Children.Add(tabs);Content=root;
        var game=Tab(tabs,"Телеметрия");var interactions=Tab(tabs,"Интерактивы");var look=Tab(tabs,"OBS и оформление");var control=Tab(tabs,"Управление");
        var profiles=Tab(tabs,"Профили и обновления");
        Heading(game,"Телеметрия ETS2");
        Help(game,"Нужен запущенный локальный сервер, совместимый с Funbit ETS2 Telemetry REST API. Проверка не требует подключения Twitch.");
        Check(game,"Включить телеметрию",A.TelemetryEnabled,v=>A.TelemetryEnabled=v);
        Field(game,"Адрес REST API",A.TelemetryUrl,v=>A.TelemetryUrl=v, v=>TelemetryService.LocalUri(v,out _));
        Check(game,"Прерывать действие, если игра на паузе (при наличии данных)",A.GuardGamePause,v=>A.GuardGamePause=v);
        Check(game,"Не выполнять действия без свежих данных телеметрии",A.RequireTelemetry,v=>A.RequireTelemetry=v);
        Number(game,"Макс. скорость для выполнения действий, км/ч (0 — без ограничения)",(int)Math.Clamp(A.MaxActionSpeed,0,200),0,200,v=>A.MaxActionSpeed=v);
        game.Children.Add(_telemetry);
        game.Children.Add(Btn("Применить и проверить подключение",()=>{if(Commit())_feedback.Text="Ожидаем данные от сервера…";}));
        game.Children.Add(Btn("Копировать ссылку на оверлей рейса",()=>Copy(_overlay.TelemetryUrl)));
        game.Children.Add(Btn("Открыть оверлей в браузере",()=>Open(_overlay.TelemetryUrl)));

        Heading(interactions,"Задания и достижения");
        Check(interactions,"Команды !скорость, !груз, !маршрут, !топливо, !достижения (после перезапуска бота)",A.InfoCommands,v=>A.InfoCommands=v);
        Check(interactions,"Разрешить зрителям назначать задания: !задание 1/2/3 (раз в 3 минуты)",A.ChatTasks,v=>A.ChatTasks=v);
        Check(interactions,"Отправлять игровые события и достижения в чат",A.GameAnnouncements,v=>A.GameAnnouncements=v);
        var tasks=new ComboBox{ItemsSource=RideProgress.Tasks,SelectedIndex=0,Margin=new Thickness(0,6,0,6)};
        interactions.Children.Add(tasks);
        interactions.Children.Add(Btn("Назначить задание",()=>_bot.Ride.SetTask(tasks.SelectedIndex)));
        interactions.Children.Add(_ride);
        Heading(interactions,"Голосование за следующий город");
        Help(interactions,"Введи 2–5 городов через запятую. Зрители голосуют командой !маршрут 1, !маршрут 2 и т. д. Выбор носит рекомендательный характер; маршрут в игре меняет стример.");
        var cities=new TextBox{Text="Берлин, Прага, Варшава",Margin=new Thickness(0,5,0,5)};interactions.Children.Add(cities);
        var sec=new TextBox{Text="45",Margin=new Thickness(0,5,0,5)};Help(interactions,"Длительность (10–300 секунд)");interactions.Children.Add(sec);
        var start=Btn("Начать голосование",()=>{});start.Click+=async(_,_)=>
        {
            if(!Commit())return;
            if(!int.TryParse(sec.Text,out int n)||n<10||n>300){_feedback.Text="Длительность от 10 до 300 секунд";return;}
            if(!_bot.IsRunning||_bot.TwitchState!=ConnState.On){_feedback.Text="Для голосования запусти бота и дождись подключения Twitch";return;}
            if(!A.InfoCommands&&!A.ChatTasks&&!_settings.General.ChatCommands&&!_settings.General.VoteEnabled){_feedback.Text="Включи команды чата и перезапусти бота";return;}
            _feedback.Text=await _bot.StartRoutePollAsync(cities.Text.Split(','),n)?"Голосование запущено":"Нужны разные города; другое голосование может быть активно";
        };
        interactions.Children.Add(start);interactions.Children.Add(Btn("Отменить голосование",_bot.RouteVoting.Cancel));interactions.Children.Add(_poll);

        Heading(look,"Тема приложения");
        Choice(look,"Тема",new[]{"Тёмная","Светлая","Пользовательская"},A.Theme,v=>A.Theme=v);
        Field(look,"Акцент пользовательской темы (#RRGGBB)",A.ThemeAccent,v=>A.ThemeAccent=v,IsHex);
        Heading(look,"Настройки оверлеев");
        Check(look,"Применять стиль также к старым оверлеям (после обновления источника OBS)",A.CustomizeExistingOverlays,v=>A.CustomizeExistingOverlays=v);
        var accent=Field(look,"Акцент",A.OverlayAccent,v=>A.OverlayAccent=v,IsHex);
        var background=Field(look,"Фон",A.OverlayBackground,v=>A.OverlayBackground=v,IsHex);
        var foreground=Field(look,"Текст",A.OverlayText,v=>A.OverlayText=v,IsHex);
        var font=Choice(look,"Шрифт",OverlayAppearance.Fonts,A.OverlayFont,v=>A.OverlayFont=v);
        var size=Number(look,"Размер шрифта, px",A.OverlayFontSize,12,40,v=>A.OverlayFontSize=v);
        var opacity=Number(look,"Непрозрачность фона, %",A.OverlayOpacity,0,100,v=>A.OverlayOpacity=v);
        var width=Number(look,"Максимальная ширина, px",A.OverlayWidth,260,1200,v=>A.OverlayWidth=v);
        var animate=Check(look,"Анимации",A.OverlayAnimation,v=>A.OverlayAnimation=v);
        var sample=new TextBlock{Text="ETS2 • Рейс\n87 км/ч     64%\nМаршрут: Берлин · 243 км",TextWrapping=TextWrapping.Wrap};
        var preview=new Border{BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(14),Padding=new Thickness(16),Child=sample,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,10,0,8)};
        look.Children.Add(preview);
        void Preview()
        {
            var a=new AdvancedSettings{OverlayAccent=accent.Text,OverlayBackground=background.Text,OverlayText=foreground.Text,
                OverlayFont=font.SelectedItem as string??"Segoe UI",OverlayFontSize=int.TryParse(size.Text,out int z)?z:18,
                OverlayOpacity=int.TryParse(opacity.Text,out int o)?o:90,OverlayWidth=int.TryParse(width.Text,out int w)?w:540,
                OverlayAnimation=animate.IsChecked==true};
            var v=OverlayAppearance.Values(a);
            var col=(Color)ColorConverter.ConvertFromString(v.Background);
            preview.Background=new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(a.OverlayOpacity,0,100)*255/100),col.R,col.G,col.B));
            preview.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(v.Accent));
            sample.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(v.Text));sample.FontFamily=new FontFamily(v.Font);
            sample.FontSize=v.Size;preview.Width=Math.Min(v.Width,590);
        }
        foreach(var f in new[]{accent,background,foreground,size,opacity,width})f.TextChanged+=(_,_)=>Preview();
        font.SelectionChanged+=(_,_)=>Preview();animate.Click+=(_,_)=>Preview();Preview();
        look.Children.Add(Btn("Применить оформление",()=>{if(Commit())_feedback.Text="Оформление сохранено. Обнови браузерный источник OBS."; }));
        look.Children.Add(Btn("Открыть настоящий оверлей",()=>{if(Commit())Open(_overlay.TelemetryUrl);}));

        Heading(control,"Режимы стрима");
        Choice(control,"Режим",new[]{"Спокойный","Обычный","Хаос"},A.Mode,v=>A.Mode=v);
        Help(control,"Спокойный: минимум 8 сек между действиями. Обычный: установленная пауза. Хаос: до 1 сек. Аварийный стоп и ограничения действуют в каждом режиме.");
        Heading(control,"Stream Deck / глобальные клавиши");
        Help(control,"Назначь на кнопку Stream Deck действие Hotkey с тем же сочетанием. Аварийный стоп настраивается в основных настройках.");
        Field(control,"Пауза/продолжение",A.PauseHotkey,v=>A.PauseHotkey=v,IsHotkey);
        Field(control,"Запуск/остановка",A.StartHotkey,v=>A.StartHotkey=v,IsHotkey);
        Field(control,"Переключение режима",A.ModeHotkey,v=>A.ModeHotkey=v,IsHotkey);
        Heading(control,"Звуковые эффекты");
        Check(control,"Звук при игровом событии или достижении",A.PlayGameSound,v=>A.PlayGameSound=v);
        var sound=Field(control,"Локальный WAV или MP3",A.SoundFile,v=>A.SoundFile=v,
            v=>v.Length==0||MainWindow.IsLocalSound(v));
        control.Children.Add(Btn("Выбрать файл…",()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="Аудио (*.wav;*.mp3)|*.wav;*.mp3"};if(d.ShowDialog(this)==true)sound.Text=d.FileName;}));
        Number(control,"Громкость, %",A.SoundVolume,0,100,v=>A.SoundVolume=v);
        control.Children.Add(Btn("Прослушать",()=>{if(Commit())_soundPreview();}));

        Heading(profiles,"Профили ETS2");
        Help(profiles,"Сохраняются настройки интерфейса, награды и клавиши ETS2. Идентификаторы приложений и секреты исключены. Загрузка сохраняет текущие подключения и перезапускает программу.");
        var profile=new TextBox{Text="Мой профиль",Margin=new Thickness(0,5,0,5)};profiles.Children.Add(profile);
        var saved=new ComboBox{Margin=new Thickness(0,5,0,5)};profiles.Children.Add(saved);
        string dir=Path.Combine(Paths.AppDir,"profiles");
        void RefreshProfiles(){saved.ItemsSource=Directory.Exists(dir)?Directory.GetFiles(dir,"*.json").OrderBy(x=>x).Select(Path.GetFileNameWithoutExtension).ToArray():Array.Empty<string>();}
        RefreshProfiles();
        profiles.Children.Add(Btn("Сохранить профиль",()=>{if(!Commit())return;try{
            string name=profile.Text.Trim();if(name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name=="."||name=="..")throw new Exception("Недопустимое имя");
            Directory.CreateDirectory(dir);string path=Path.Combine(dir,name+".json");
            if(File.Exists(path)&&MessageBox.Show(this,"Заменить профиль?","Профили",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            SecretStorage.AtomicWrite(path,_settings.ExportPublic());RefreshProfiles();saved.SelectedItem=name;_feedback.Text="Профиль сохранён";
        }catch(Exception e){_feedback.Text=e.Message;}}));
        var load=Btn("Загрузить выбранный профиль",()=>{});load.Click+=async(_,_)=>
        {if(saved.SelectedItem is not string name)return;if(MessageBox.Show(this,"Загрузить профиль и перезапустить программу?","Профили",MessageBoxButton.YesNo)==MessageBoxResult.Yes){await _loadProfile(Path.Combine(dir,name+".json"));Close();}};
        profiles.Children.Add(load);
        Heading(profiles,"Обновления");
        Field(profiles,"GitHub репозиторий проекта: владелец/репозиторий",A.UpdateRepository,v=>A.UpdateRepository=v);
        Check(profiles,"Проверять новые версии при запуске",A.CheckUpdatesOnLaunch,v=>A.CheckUpdatesOnLaunch=v);
        var update=Btn("Проверить обновления",()=>{});update.Click+=async(_,_)=>
        {
            if(!Commit())return;update.IsEnabled=false;
            try { var r=await UpdateCheck.CheckAsync(A.UpdateRepository);_feedback.Text=r.Message;if(r.Url!=null&&MessageBox.Show(this,r.Message+". Открыть страницу релиза?","Обновление",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Open(r.Url); }
            finally{update.IsEnabled=true;}
        };
        profiles.Children.Add(update);
        _timer.Tick+=(_,_)=>RefreshLive();_timer.Start();RefreshLive();Closed+=(_,_)=>_timer.Stop();
    }
    private void RefreshLive()
    {
        var t=_bot.Telemetry.Current;
        _telemetry.Text=_bot.Telemetry.Status+"\n"+(t.Live?$"Скорость {t.SpeedText}  •  топливо {t.Fuel}  •  макс. износ {t.Format(t.Damage,"%")}\nМаршрут: {t.Route}\nГруз: {t.Cargo}":"Показания недоступны");
        var stats=_bot.Ride.Summary();
        _ride.Text=$"Задание: {_bot.Ride.TaskText}\nПройдено: {stats.Distance:0.0} км · макс. скорость {stats.MaxSpeed:0} км/ч · выполнено {stats.TasksCompleted}\nДостижения: {stats.Achievements}";
        var p=_bot.RouteVoting.Snapshot();_poll.Text=p.Active?$"{p.Remaining} сек · "+string.Join(" | ",p.Cities.Select((x,i)=>$"{x}: {p.Votes[i]}")):p.Result;
    }
    private bool Commit()
    {
        try{ foreach(var a in _validate)a();foreach(var a in _commit)a();_settings.Save();_apply();return true; }
        catch(Exception e){_feedback.Text=e.Message;return false;}
    }
    private static bool IsHex(string v)=>v.Length==7&&v[0]=='#'&&v.Skip(1).All(Uri.IsHexDigit);
    private static bool IsHotkey(string v)=>v.Length==0||PanicHotkey.TryParse(v,out _,out _);
    private static StackPanel Tab(TabControl tabs,string label)
    {
        var p=new StackPanel{Margin=new Thickness(14)};
        var tab=new TabItem{Header=label,Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        tabs.Items.Add(tab);return p;
    }
    private static void Heading(Panel p,string text){p.Children.Add(new TextBlock{Text=text,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,8)});}
    private static void Help(Panel p,string text){var t=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,4)};t.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");p.Children.Add(t);}
    private static Button Btn(string label,Action click){var b=new Button{Content=label,Margin=new Thickness(0,5,8,5),HorizontalAlignment=HorizontalAlignment.Left};b.Click+=(_,_)=>click();return b;}
    private TextBox Field(Panel p,string label,string value,Action<string> set,Func<string,bool>? check=null)
    {
        Help(p,label);var input=new TextBox{Text=value??"",Margin=new Thickness(0,0,0,4)};p.Children.Add(input);
        _validate.Add(()=>{if(check!=null&&!check(input.Text.Trim()))throw new Exception("Проверь поле: "+label);});
        _commit.Add(()=>set(input.Text.Trim()));return input;
    }
    private TextBox Number(Panel p,string label,int value,int min,int max,Action<int> set)=>Field(p,label,Math.Clamp(value,min,max).ToString(),v=>set(int.Parse(v)),v=>int.TryParse(v,out int n)&&n>=min&&n<=max);
    private CheckBox Check(Panel p,string label,bool value,Action<bool> set)
    {
        var c=new CheckBox{Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap},IsChecked=value,Margin=new Thickness(0,6,0,6)};p.Children.Add(c);_commit.Add(()=>set(c.IsChecked==true));return c;
    }
    private ComboBox Choice(Panel p,string label,string[] items,string value,Action<string> set)
    {
        Help(p,label);var c=new ComboBox{ItemsSource=items,SelectedIndex=Math.Max(0,Array.IndexOf(items,value)),Margin=new Thickness(0,0,0,4)};p.Children.Add(c);_commit.Add(()=>set(c.SelectedItem as string??items[0]));return c;
    }
    private void Copy(string url){try{Clipboard.SetText(url);_feedback.Text="Ссылка скопирована";}catch(Exception e){_feedback.Text=e.Message;}}
    private void Open(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception e){_feedback.Text=e.Message;}}
}
