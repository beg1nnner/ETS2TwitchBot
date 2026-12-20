using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace EtsBot;

/// <summary>Редактор блоков; перед сохранением использует тот же парсер, что и исполнитель.</summary>
public sealed class ActionBuilderWindow : Window
{
    private readonly ObservableCollection<string> _lines;
    private readonly ListBox _list;
    private readonly ComboBox _kind,_key;
    private readonly TextBox _value,_interval;
    private readonly TextBlock _error=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
    private readonly AppSettings _settings;
    public string Result { get; private set; }="";
    public ActionBuilderWindow(AppSettings s,string text)
    {
        _settings=s;Title="Конструктор действий";Width=660;Height=590;MinWidth=530;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"BgBrush");SetResourceReference(ForegroundProperty,"TextBrush");
        _lines=new ObservableCollection<string>(text.Replace("\r","").Split('\n').Where(x=>!string.IsNullOrWhiteSpace(x)));
        var root=new DockPanel{Margin=new Thickness(16)};Content=root;
        var editor=new StackPanel();DockPanel.SetDock(editor,Dock.Top);root.Children.Add(editor);
        editor.Children.Add(new TextBlock{Text="Добавляй и перемещай блоки. Для повторения окружи блоки парой Repeat / End.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
        _kind=new ComboBox{ItemsSource=new[]{"Нажать (press)","Удерживать (hold)","Пауза (wait)","Прокрутить вверх","Прокрутить вниз","Начать повтор (repeat)","Конец повтора (end)"},SelectedIndex=0,Margin=new Thickness(0,0,0,6)};
        editor.Children.Add(_kind);
        _key=new ComboBox{ItemsSource=s.Keys.Select(x=>x.Name).Concat(KeySender.AllKeys).Distinct().OrderBy(x=>x).ToArray(),IsEditable=true,Text="horn",Margin=new Thickness(0,0,0,6)};
        editor.Children.Add(_key);
        _value=new TextBox{Text="1",Margin=new Thickness(0,0,0,6)};
        _interval=new TextBox{Text="0.15",Margin=new Thickness(0,0,0,6)};
        var valueLabel=new TextBlock{Text="Количество или секунды"};editor.Children.Add(valueLabel);editor.Children.Add(_value);
        var intervalLabel=new TextBlock{Text="Интервал между нажатиями / прокрутками, сек"};editor.Children.Add(intervalLabel);editor.Children.Add(_interval);
        void UpdateInputs(){int n=_kind.SelectedIndex;_key.IsEnabled=n==0||n==1;_value.IsEnabled=n!=6;_interval.IsEnabled=n==0||n==3||n==4;}
        _kind.SelectionChanged+=(_,_)=>UpdateInputs();UpdateInputs();
        var tools=new WrapPanel();editor.Children.Add(tools);
        tools.Children.Add(Button("Добавить",()=>Add(false)));tools.Children.Add(Button("Заменить выбранный",()=>Add(true)));
        tools.Children.Add(Button("↑",()=>Move(-1)));tools.Children.Add(Button("↓",()=>Move(1)));tools.Children.Add(Button("Удалить",()=>{if(_list.SelectedIndex>=0)_lines.RemoveAt(_list.SelectedIndex);}));
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        footer.Children.Add(_error);
        var buttons=new WrapPanel();footer.Children.Add(buttons);
        buttons.Children.Add(Button("Сохранить блоки",Save));buttons.Children.Add(Button("Отмена",()=>DialogResult=false));
        _list=new ListBox{ItemsSource=_lines,Margin=new Thickness(0,10,0,10)};root.Children.Add(_list);
        _list.SelectionChanged+=(_,_)=>LoadSelected();
        _lines.CollectionChanged+=(_,_)=>Validate();Validate();
    }
    private static Button Button(string label,Action a){var b=new Button{Content=label,Margin=new Thickness(0,4,8,4)};b.Click+=(_,_)=>a();return b;}
    private void Add(bool replace)
    {
        string count=_value.Text.Trim().Replace(',','.');string interval=_interval.Text.Trim().Replace(',','.');
        string line=_kind.SelectedIndex switch
        {0=>$"press {_key.Text.Trim()} {count} {interval}",1=>$"hold {_key.Text.Trim()} {count}",2=>$"wait {count}",
         3=>$"scroll up {count} {interval}",4=>$"scroll down {count} {interval}",5=>$"repeat {count}",_=>"end"};
        if(_kind.SelectedIndex<5 && !ActionScript.Parse(line,_settings.KeyExists).Ok)
        {_error.Text="Проверь клавишу и числовые параметры";return;}
        if(replace&&_list.SelectedIndex>=0){int i=_list.SelectedIndex;_lines[i]=line;_list.SelectedIndex=i;}
        else{int i=_list.SelectedIndex<0?_lines.Count:_list.SelectedIndex+1;_lines.Insert(i,line);_list.SelectedIndex=i;}
    }
    private void LoadSelected()
    {
        if(_list.SelectedItem is not string line)return;
        var p=line.Trim().Split(' ',StringSplitOptions.RemoveEmptyEntries);if(p.Length==0)return;
        int n=p[0] switch{"press"=>0,"hold"=>1,"wait"=>2,"scroll"=>p.Length>1&&p[1]=="down"?4:3,"repeat"=>5,"end"=>6,_=>-1};
        if(n<0)return;_kind.SelectedIndex=n;
        if(n<2&&p.Length>1)_key.Text=p[1];
        int i=n is 0 or 1 or 3 or 4?2:1;
        _value.Text=p.Length>i?p[i]:"1";_interval.Text=p.Length>i+1?p[i+1]:"0.15";
    }
    private void Move(int d){int i=_list.SelectedIndex;if(i>=0&&i+d>=0&&i+d<_lines.Count){_lines.Move(i,i+d);_list.SelectedIndex=i+d;}}
    private bool Validate()
    {
        var p=ActionScript.Parse(string.Join("\n",_lines),_settings.KeyExists);
        _error.Text=p.Ok?$"Блоков: {_lines.Count} · около {ActionScript.Estimate(p.Steps,_settings.General.TapSeconds):0.0} сек":string.Join("\n",p.Errors.Take(3));
        return p.Ok&&p.Steps.Count>0;
    }
    private void Save(){if(!Validate())return;Result=string.Join("\n",_lines);DialogResult=true;}
}
