using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace LightReader;

public partial class NativeReaderWindow
{
    readonly Grid stitchFooter=new();
    readonly Dictionary<string,CheckBox> inspectorRules=new();
    bool updatingInspectorRules;
    readonly Grid stitchInputToolbar=new();
    FrameworkElement readerBrand=null!,readerNavigation=null!;
    Border? textCountPill;
    Grid readerTextGrid=null!;
    Ellipse? playerStateDot;
    TextBlock? statusSeparator,captureLabel,imageLabel,inspectorLabel;
    Button? themeToggleButton,inspectorToggleButton,smallerBtn,largerBtn,clearBtn;
    FrameworkElement? toolbarDivider;
    readonly List<Button> titleCaptionButtons=new();
    bool MinimalReadingChrome=>!compact&&(WindowFrame.Height>0&&!double.IsNaN(WindowFrame.Height)?WindowFrame.Height:ActualHeight)<600;
    readonly TextBlock stitchFontIndicator=new(){FontSize=11,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,2,0)};
    StackPanel stitchModeControls=null!;
    Button stitchReadMode=null!;
    readonly Dictionary<double,Button> stitchRateButtons=new();
    readonly List<System.Windows.Controls.Primitives.Popup> tuningPopups=new();
    StackPanel stitchImagePlaceholder=null!;
    readonly TextBlock stitchImageDetails=new(){FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};
    static void Unparent(FrameworkElement element){if(element.Parent is Panel panel)panel.Children.Remove(element);else if(element.Parent is Decorator decorator)decorator.Child=null;else if(element.Parent is ContentControl content)content.Content=null;}
    Button StitchAction(string text,string tip,RoutedEventHandler action){
        var b=new Button{Content=text,ToolTip=tip,MinHeight=28,Padding=new Thickness(6,3,6,3),Margin=new Thickness(1,0,1,0),Style=(Style)FindResource("QuietButton")};
        var symbol=tip switch{"阅读模式"=>"auto_stories","原图对照与过滤"=>"view_sidebar","填入示例"=>"description","清空工作区"=>"delete_sweep","后退一句"=>"skip_previous","前进一句"=>"skip_next","音调与音量"=>"graphic_eq",_=>null};
        if(symbol is not null){
            if(tip is "阅读模式" or "原图对照与过滤"){var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(StitchAssets.Icon(symbol,15));var label=new TextBlock{Text=text,FontSize=12,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,0,0)};if(tip=="原图对照与过滤")inspectorLabel=label;row.Children.Add(label);b.Content=row;}
            else StitchAssets.SetIcon(b,symbol,17);
        }
        System.Windows.Automation.AutomationProperties.SetName(b,tip);b.Click+=action;return b;
    }
    void ApplyExportedStitchLayout()
    {
        Title="轻读 · 静谧声阅";
        FontFamily=StitchAssets.Body;
        Editor.FontFamily=StitchAssets.Body;
        var shell=(Grid)WindowFrame.Child;var titlePanel=shell.Children.OfType<DockPanel>().First();
        titlePanel.LastChildFill=false;
        titlePanel.Margin=new Thickness(14,0,12,0);readerPage.Margin=new Thickness(0);
        shell.RowDefinitions[0].Height=new GridLength(46);shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        WindowFrame.Padding=new Thickness(0);WindowFrame.BorderThickness=new Thickness(1);WindowFrame.CornerRadius=new CornerRadius(14);
        var mark=titlePanel.Children.OfType<StackPanel>().Last();titlePanel.Children.Remove(mark);titlePanel.Children.Insert(0,mark);DockPanel.SetDock(mark,Dock.Left);
        readerBrand=mark;
        MainMenuButton.Visibility=Visibility.Collapsed;
        var oldMark=mark.Children.OfType<Image>().FirstOrDefault();if(oldMark is not null)mark.Children.Remove(oldMark);
        var brandIcon=StitchAssets.Icon("record_voice_over",14);brandIcon.SetResourceReference(TextBlock.ForegroundProperty,"PrimaryTextBrush");
        var brandBadge=new Border{Child=brandIcon,Width=24,Height=24,CornerRadius=new CornerRadius(7)};brandBadge.SetResourceReference(Border.BackgroundProperty,"PrimaryBrush");mark.Children.Insert(0,brandBadge);
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,10,0)};brand.Children.Add(new TextBlock{Text="声阅",FontFamily=StitchAssets.Heading,FontSize=13.5,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center});mark.Children.Insert(1,brand);

        var navigation=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
        Unparent(HistoryNavButton);HistoryNavButton.Visibility=Visibility.Collapsed;
        foreach(var b in new[]{ReadNavButton,settingsNav}){if(b is null)continue;Unparent(b);b.Height=26;b.MinHeight=26;b.Width=52;b.Margin=new Thickness(1,0,1,0);b.Padding=new Thickness(6,2,6,2);b.FontSize=12;b.Content=b==ReadNavButton?"阅读":"设置";WindowChrome.SetIsHitTestVisibleInChrome(b,true);navigation.Children.Add(b);}
        var navFrame=new Border{Child=navigation,CornerRadius=new CornerRadius(8),Padding=new Thickness(2),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,8,0)};navFrame.SetResourceReference(Border.BackgroundProperty,"GlassBrush");
        DockPanel.SetDock(navFrame,Dock.Left);titlePanel.Children.Add(navFrame);WindowChrome.SetIsHitTestVisibleInChrome(navigation,true);WindowChrome.SetIsHitTestVisibleInChrome(navFrame,true);
        readerNavigation=navFrame;

        Unparent(TextCount);TextCount.FontSize=11;TextCount.VerticalAlignment=VerticalAlignment.Center;
        textCountPill=new Border{Child=TextCount,CornerRadius=new CornerRadius(10),Padding=new Thickness(9,3,9,3),VerticalAlignment=VerticalAlignment.Center};
        textCountPill.SetResourceReference(Border.BackgroundProperty,"GlassBrush");
        DockPanel.SetDock(textCountPill,Dock.Left);titlePanel.Children.Add(textCountPill);

        Unparent(PinButton);Unparent(CompactButton);var captions=titlePanel.Children.OfType<StackPanel>().First(x=>x!=mark&&x!=navigation);
        captions.Children.Insert(0,CompactButton);captions.Children.Insert(0,PinButton);CompactButton.Style=(Style)FindResource("QuietButton");
        StitchAssets.SetIcon(CompactButton,"picture_in_picture_alt",16);StitchAssets.SetIcon(PinButton,"push_pin",16);
        themeToggleButton=StitchAction("","切换外观模式",ToggleTheme);themeToggleButton.Width=28;themeToggleButton.Height=28;themeToggleButton.Padding=new Thickness(0);StitchAssets.SetIcon(themeToggleButton,"dark_mode",16);captions.Children.Insert(2,themeToggleButton);
        foreach(var b in captions.Children.OfType<Button>()){
            b.Width=28;b.Height=28;b.MinHeight=26;b.Margin=new Thickness(0);b.Padding=new Thickness(0);
            if(b.ToolTip?.ToString()=="最小化")StitchAssets.SetIcon(b,"minimize",16);
            if(b==MaximizeCaptionButton)StitchAssets.SetIcon(b,"crop_square",15);
            if(b.ToolTip?.ToString()=="关闭")StitchAssets.SetIcon(b,"close",16);
            titleCaptionButtons.Add(b);
        }
        bottomNavigation.Visibility=Visibility.Collapsed;

        // Unified single-bar reading tools placed cleanly in the top title strip.
        var input=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        Unparent(PasteButton);PasteButton.Visibility=Visibility.Collapsed;Unparent(OcrEngineChoice);OcrEngineChoice.Visibility=Visibility.Collapsed;
        foreach(var c in new FrameworkElement[]{CaptureButton,ImageOcrButton}){Unparent(c);input.Children.Add(c);c.Margin=new Thickness(1,0,1,0);c.Height=32;c.MinHeight=30;}
        PasteButton.Style=(Style)FindResource("PrimaryButton");PasteButton.Padding=CaptureButton.Padding=ImageOcrButton.Padding=new Thickness(7,3,7,3);
        CaptureButton.Style=(Style)FindResource("QuietButton");ImageOcrButton.Style=(Style)FindResource("QuietButton");
        foreach(var pair in new[]{(PasteButton,"content_paste","粘贴"),(CaptureButton,"crop_free","截屏"),(ImageOcrButton,"add_photo_alternate","图片")}){
            var content=new StackPanel{Orientation=Orientation.Horizontal};content.Children.Add(StitchAssets.Icon(pair.Item2,15));var label=new TextBlock{Text=pair.Item3,FontSize=12,Margin=new Thickness(4,0,0,0),VerticalAlignment=VerticalAlignment.Center};if(pair.Item1==CaptureButton)captureLabel=label;else if(pair.Item1==ImageOcrButton)imageLabel=label;content.Children.Add(label);pair.Item1.Content=content;
        }

        Unparent(Header);Unparent(OcrBar);
        readerPage.RowDefinitions[0].Height=new GridLength(0);
        readerPage.RowDefinitions[1].Height=new GridLength(0);
        Header.Children.Clear();Header.Margin=new Thickness(0,0,6,0);Header.Height=40;Header.MinHeight=40;Header.Background=Brushes.Transparent;Header.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(Header,Dock.Right);titlePanel.Children.Add(Header);

        var modes=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};stitchModeControls=modes;
        Unparent(EditButton);EditButton.Visibility=Visibility.Collapsed;
        stitchReadMode=StitchAction("阅读模式","阅读模式",PreviewReading);stitchReadMode.Visibility=Visibility.Collapsed;
        var divider=new Border{Width=1,Height=14,Margin=new Thickness(4,0,4,0),VerticalAlignment=VerticalAlignment.Center};divider.SetResourceReference(Border.BackgroundProperty,"LineBrush");toolbarDivider=divider;
        smallerBtn=StitchAction("A−","减小阅读字号",Smaller);smallerBtn.Width=26;smallerBtn.Height=26;smallerBtn.MinHeight=24;smallerBtn.Padding=new Thickness(0);smallerBtn.FontSize=11;
        largerBtn=StitchAction("A+","增大阅读字号",Larger);largerBtn.Width=26;largerBtn.Height=26;largerBtn.MinHeight=24;largerBtn.Padding=new Thickness(0);largerBtn.FontSize=11;
        inspectorToggleButton=StitchAction("侧栏","原图对照与过滤",(_,_)=>{originalRequested=!originalRequested;AdaptPanels();});inspectorToggleButton.Height=28;inspectorToggleButton.MinHeight=26;inspectorToggleButton.Padding=new Thickness(7,3,7,3);
        clearBtn=StitchAction("","清空工作区",Clear);clearBtn.Width=28;clearBtn.Height=28;clearBtn.MinHeight=26;clearBtn.Padding=new Thickness(0);
        modes.Children.Add(divider);modes.Children.Add(smallerBtn);modes.Children.Add(stitchFontIndicator);modes.Children.Add(largerBtn);modes.Children.Add(inspectorToggleButton);modes.Children.Add(clearBtn);
        stitchInputToolbar.Margin=new Thickness(0);stitchInputToolbar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});stitchInputToolbar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});stitchInputToolbar.Children.Add(input);Grid.SetColumn(modes,1);stitchInputToolbar.Children.Add(modes);Header.Children.Add(stitchInputToolbar);

        // Calm paper reading surface without heavy inner metadata banner.
        var textBorder=(Border)ReadingArea.Children[0];var textGrid=(Grid)textBorder.Child;var heading=textGrid.Children.OfType<DockPanel>().First();textGrid.Children.Remove(heading);
        Unparent(SourceLabel);SourceLabel.Visibility=Visibility.Collapsed;
        readerTextGrid=textGrid;
        textGrid.Margin=new Thickness(48,30,48,26);
        textBorder.BorderThickness=new Thickness(1);textBorder.CornerRadius=new CornerRadius(14);textBorder.MaxWidth=760;textBorder.HorizontalAlignment=HorizontalAlignment.Center;
        ReadingArea.Margin=new Thickness(24,14,24,6);ReadingArea.HorizontalAlignment=HorizontalAlignment.Center;
        if(!SystemParameters.HighContrast)textBorder.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(15,23,42),Opacity=.035,BlurRadius=16,ShadowDepth=3,Direction=270};
        ReadingView.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;Editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;OriginalScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;

        // Unified 3-tab inspector card styling.
        OriginalPanel.CornerRadius=new CornerRadius(14);OriginalPanel.Padding=new Thickness(14);OriginalPanel.Margin=new Thickness(14,0,0,0);
        OriginalPanel.SetResourceReference(Border.BackgroundProperty,"CardBrush");
        OriginalPanel.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
        OriginalPanel.BorderThickness=new Thickness(1);
        BuildStitchInspector();

        // Floating acoustic player capsule anchored cleanly inside bottom PlayerDock.
        Unparent(PlayerDock);Grid.SetRow(PlayerDock,2);shell.Children.Add(PlayerDock);
        PlayerDock.Background=Brushes.Transparent;PlayerDock.BorderThickness=new Thickness(0);PlayerDock.CornerRadius=new CornerRadius(0);
        PlayerDock.Padding=new Thickness(16,5,16,5);PlayerDock.Margin=new Thickness(0);PlayerDock.Height=72;PlayerDock.MinHeight=72;
        PlayerDock.Child=null;PlayerDock.Child=stitchFooter;

        var capsule=new Border{MaxWidth=820,CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),Padding=new Thickness(14,4,14,4)};
        capsule.SetResourceReference(Border.BackgroundProperty,"CardBrush");
        capsule.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
        if(!SystemParameters.HighContrast)capsule.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(15,23,42),Opacity=.05,BlurRadius=18,ShadowDepth=4,Direction=270};
        stitchFooter.Children.Add(capsule);

        var capsuleGrid=new Grid();
        capsuleGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        capsuleGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        capsule.Child=capsuleGrid;

        // Progress strip (Row 0 inside capsule)
        Unparent(ProgressPanel);Unparent(Seek);Unparent(PositionLabel);Unparent(PlayerState);Unparent(Status);
        ProgressPanel.Children.Clear();ProgressPanel.RowDefinitions.Clear();ProgressPanel.ColumnDefinitions.Clear();
        ProgressPanel.Margin=new Thickness(0,0,0,3);
        ProgressPanel.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        ProgressPanel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        ProgressPanel.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});

        var stateLeft=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        playerStateDot=new Ellipse{Width=6,Height=6,Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Center};
        playerStateDot.SetResourceReference(Shape.FillProperty,"MutedBrush");
        PlayerState.FontSize=11;PlayerState.VerticalAlignment=VerticalAlignment.Center;
        statusSeparator=new TextBlock{Text="·",FontSize=11,Margin=new Thickness(5,0,5,0),VerticalAlignment=VerticalAlignment.Center};
        statusSeparator.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        Status.FontSize=11;Status.MaxWidth=210;Status.VerticalAlignment=VerticalAlignment.Center;
        stateLeft.Children.Add(playerStateDot);stateLeft.Children.Add(PlayerState);stateLeft.Children.Add(statusSeparator);stateLeft.Children.Add(Status);
        ProgressPanel.Children.Add(stateLeft);

        Seek.MinHeight=16;Seek.Height=16;Grid.SetColumn(Seek,1);ProgressPanel.Children.Add(Seek);
        PositionLabel.FontSize=11;PositionLabel.VerticalAlignment=VerticalAlignment.Center;PositionLabel.Margin=new Thickness(8,0,0,0);Grid.SetColumn(PositionLabel,2);ProgressPanel.Children.Add(PositionLabel);
        capsuleGrid.Children.Add(ProgressPanel);

        // Controls bar (Row 1 inside capsule)
        var controlsRow=new Grid();Grid.SetRow(controlsRow,1);
        controlsRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        controlsRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        controlsRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        capsuleGrid.Children.Add(controlsRow);

        Unparent(Voice);Grid.SetColumn(Voice,0);Voice.HorizontalAlignment=HorizontalAlignment.Left;Voice.Width=190;Voice.Height=32;Voice.MinHeight=30;Engine.FontSize=12;BuildStitchVoiceTile();
        controlsRow.Children.Add(Voice);

        Unparent(PlaybackControls);Unparent(RestartButton);Unparent(CaretButton);Unparent(RateChoice);
        PlaybackControls.Children.Insert(0,RestartButton);
        PlaybackControls.Children.Insert(1,CaretButton);
        var prevBtn=StitchAction("","后退一句",async(_,_)=>{var range=SentenceFocus.Range(Editor.Text,position);var previous=SentenceFocus.Range(Editor.Text,Math.Max(0,range.Start-1));CancelRead();await Begin(previous.Start);});
        prevBtn.Width=28;prevBtn.Height=28;prevBtn.MinHeight=26;prevBtn.Padding=new Thickness(0);
        PlaybackControls.Children.Insert(2,prevBtn);
        var nextBtn=StitchAction("","前进一句",async(_,_)=>{var range=SentenceFocus.Range(Editor.Text,position);if(range.End<Editor.Text.Length){CancelRead();await Begin(range.End);}});
        nextBtn.Width=28;nextBtn.Height=28;nextBtn.MinHeight=26;nextBtn.Padding=new Thickness(0);
        PlaybackControls.Children.Add(nextBtn);

        PlaybackControls.HorizontalAlignment=HorizontalAlignment.Center;
        RestartButton.Content="↶";RestartButton.ToolTip="从头朗读";RestartButton.Width=28;RestartButton.Height=28;RestartButton.MinHeight=26;RestartButton.Padding=new Thickness(0);RestartButton.FontSize=13;RestartButton.Style=(Style)FindResource("QuietButton");
        CaretButton.Visibility=Visibility.Collapsed;
        PlayButton.Height=32;PlayButton.MinHeight=30;PlayButton.MinWidth=78;PlayButton.Padding=new Thickness(14,4,14,4);
        StopButton.Content="■";StopButton.ToolTip="停止 (Esc)";StopButton.Width=28;StopButton.Height=28;StopButton.MinHeight=26;StopButton.Padding=new Thickness(0);StopButton.Style=(Style)FindResource("QuietButton");
        ExpandButton.Height=30;ExpandButton.MinHeight=28;ExpandButton.Padding=new Thickness(10,3,10,3);
        Grid.SetColumn(PlaybackControls,1);controlsRow.Children.Add(PlaybackControls);

        var right=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(right,2);controlsRow.Children.Add(right);
        right.Children.Add(RateChoice);RateChoice.Width=70;RateChoice.Height=30;RateChoice.MinHeight=28;RateChoice.Padding=new Thickness(8,3,6,3);
        var pitchButton=StitchAction("","音调调节",(_,_)=>{});pitchButton.Width=28;pitchButton.Height=28;pitchButton.MinHeight=26;pitchButton.Padding=new Thickness(0);StitchAssets.SetIcon(pitchButton,"graphic_eq",16);right.Children.Add(pitchButton);BuildTuningPopup(pitchButton,Pitch,PitchLabel);
        var volumeButton=StitchAction("","音量调节",(_,_)=>{});volumeButton.Width=28;volumeButton.Height=28;volumeButton.MinHeight=26;volumeButton.Padding=new Thickness(0);StitchAssets.SetIcon(volumeButton,"volume_up",16);right.Children.Add(volumeButton);BuildTuningPopup(volumeButton,Volume,VolumeLabel);

        VoicePanel.Visibility=Visibility.Collapsed;Unparent(VoiceSearch);settingsActions.Children.Add(VoiceSearch);VoiceSearch.Width=240;StatusPanel.Visibility=Visibility.Collapsed;
        Closed+=(_,_)=>{foreach(var popup in tuningPopups)popup.IsOpen=false;};
        SizeChanged+=(_,_)=>LayoutStitchFooter();readerPage.SizeChanged+=(_,_)=>LayoutStitchFooter();LayoutStitchFooter();
    }
    void BuildTuningPopup(Button button,Slider slider,TextBlock label){
        Unparent(slider);Unparent(label);var values=new StackPanel{Width=210};label.FontSize=12;label.Margin=new Thickness(0,0,0,6);values.Children.Add(label);values.Children.Add(slider);
        var border=new Border{Child=values,CornerRadius=new CornerRadius(12),Padding=new Thickness(14),BorderThickness=new Thickness(1)};border.SetResourceReference(Border.BackgroundProperty,"CardBrush");border.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
        var popup=new System.Windows.Controls.Primitives.Popup{Child=border,PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Top,StaysOpen=false,AllowsTransparency=true};((Grid)WindowFrame.Child).Children.Add(popup);button.Click+=(_,_)=>popup.IsOpen=!popup.IsOpen;tuningPopups.Add(popup);
    }
    void RefreshStitchRates(){if(stitchFooter.Children.Count>0)LayoutStitchFooter();}
    void RefreshInspectorRules(){updatingInspectorRules=true;try{foreach(var item in inspectorRules)item.Value.IsChecked=state.ReadingPreferences.Enabled(item.Key);}finally{updatingInspectorRules=false;}UpdateInspectorSummary();}
    void LayoutStitchFooter(){
        var minimal=MinimalReadingChrome;
        var onSettings=pageHost.Visibility==Visibility.Visible;
        Header.Visibility=compact||minimal||onSettings?Visibility.Collapsed:Visibility.Visible;
        if(textCountPill is not null)textCountPill.Visibility=compact||minimal||onSettings?Visibility.Collapsed:Visibility.Visible;
        readerBrand.Visibility=minimal?Visibility.Collapsed:Visibility.Visible;
        readerNavigation.Visibility=compact||(minimal&&!onSettings)?Visibility.Collapsed:Visibility.Visible;
        readerTextGrid.Margin=minimal?new Thickness(24,12,24,10):new Thickness(48,30,48,26);
        ReadingArea.Margin=minimal?new Thickness(12,6,12,4):new Thickness(24,14,24,6);
        ReadingArea.Width=Math.Max(0,Math.Min(1440,readerPage.ActualWidth>0?readerPage.ActualWidth:ActualWidth)-(minimal?24:48));
        PlayerDock.Padding=compact?new Thickness(8,2,8,6):minimal?new Thickness(12,2,12,6):new Thickness(16,2,16,10);
        var viewportWidth=WindowFrame.Width>0&&!double.IsNaN(WindowFrame.Width)?WindowFrame.Width:ActualWidth;
        bool narrow=viewportWidth<960||compact;
        foreach(var lbl in new[]{captureLabel,imageLabel,inspectorLabel})if(lbl is not null)lbl.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        foreach(var btn in new[]{CaptureButton,ImageOcrButton,inspectorToggleButton})if(btn is not null){btn.Width=narrow?24:double.NaN;btn.Padding=narrow?new Thickness(0):new Thickness(7,3,7,3);btn.Margin=narrow?new Thickness(0):new Thickness(1,0,1,0);}
        foreach(var btn in new[]{smallerBtn,largerBtn,clearBtn})if(btn is not null){btn.Width=narrow?22:26;btn.Margin=narrow?new Thickness(0):new Thickness(1,0,1,0);}
        if(toolbarDivider is not null)toolbarDivider.Margin=narrow?new Thickness(2,0,2,0):new Thickness(4,0,4,0);
        foreach(var btn in titleCaptionButtons)btn.Width=narrow?24:28;
        Voice.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        RateChoice.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        if(statusSeparator is not null)statusSeparator.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        Status.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        Status.MaxWidth=viewportWidth<1120?140:220;
        Voice.Width=narrow?154:194;
    }
}
