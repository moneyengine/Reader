using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace LightReader;

public partial class NativeReaderWindow
{
    readonly TextBlock inspectorActiveCount=new(){FontSize=11,VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock inspectorCodeSummary=new(){FontSize=11,TextWrapping=TextWrapping.Wrap};
    readonly Dictionary<string,Button> inspectorTabButtons=new();
    readonly Dictionary<string,UIElement> inspectorTabPanels=new();
    string activeInspectorTab="ocr";
    Button inspectorExport=null!,inspectorRetry=null!;
    string? countedInspectorText;
    int inspectorCodeBlocks;
    Button InspectorIcon(string glyph,string title,RoutedEventHandler action){var button=StitchAction("",title,action);StitchAssets.SetIcon(button,glyph,15);button.Width=26;button.Height=26;button.MinHeight=24;button.Margin=new Thickness(1,0,1,0);button.Padding=new Thickness(0);return button;}
    void SelectInspectorTab(string tab)
    {
        activeInspectorTab=tab;
        foreach(var item in inspectorTabPanels)item.Value.Visibility=item.Key==tab?Visibility.Visible:Visibility.Collapsed;
        foreach(var item in inspectorTabButtons){
            bool active=item.Key==tab;
            item.Value.SetResourceReference(Control.BackgroundProperty,active?"CardBrush":"GlassBrush");
            item.Value.SetResourceReference(Control.ForegroundProperty,active?"InkBrush":"MutedBrush");
            item.Value.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
        }
        if(tab=="dict")RefreshDictionary(null,new());
    }
    void BuildStitchInspector()
    {
        Unparent(OriginalImage);Unparent(OriginalScroll);OriginalPanel.Child=null;
        var root=new DockPanel();
        var topBar=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(topBar,Dock.Top);root.Children.Add(topBar);
        var closeBtn=InspectorIcon("close","收起侧栏",CloseOriginal);DockPanel.SetDock(closeBtn,Dock.Right);topBar.Children.Add(closeBtn);
        var tabGrid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        foreach(var entry in new[]{("ocr","原图"),("filter","过滤"),("dict","词典")}){
            var key=entry.Item1;
            var btn=new Button{Content=entry.Item2,MinHeight=28,Height=28,Padding=new Thickness(6,2,6,2),Margin=new Thickness(1),FontSize=12,BorderThickness=new Thickness(0)};
            btn.Click+=(_,_)=>SelectInspectorTab(key);
            inspectorTabButtons[key]=btn;tabGrid.Children.Add(btn);
        }
        var tabShell=new Border{Child=tabGrid,CornerRadius=new CornerRadius(10),Padding=new Thickness(2),Margin=new Thickness(0,0,6,0)};
        tabShell.SetResourceReference(Border.BackgroundProperty,"GlassBrush");
        topBar.Children.Add(tabShell);

        var tabHost=new Grid();root.Children.Add(tabHost);

        // 1. Original Image OCR Tab
        var photo=new StackPanel();
        var viewport=new Border{CornerRadius=new CornerRadius(10),ClipToBounds=true,Height=184};
        viewport.SetResourceReference(Border.BackgroundProperty,"LensBrush");
        var viewportGrid=new Grid();OriginalScroll.Height=184;OriginalScroll.Content=OriginalImage;viewportGrid.Children.Add(OriginalScroll);
        stitchImagePlaceholder=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        var phIcon=StitchAssets.Icon("image_search",28);phIcon.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        stitchImagePlaceholder.Children.Add(phIcon);
        var phText=new TextBlock{Text="无关联原图",FontSize=12,Margin=new Thickness(0,8,0,0)};phText.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        stitchImagePlaceholder.Children.Add(phText);viewportGrid.Children.Add(stitchImagePlaceholder);
        viewport.Child=viewportGrid;photo.Children.Add(viewport);

        var photoToolbar=new DockPanel{Margin=new Thickness(0,10,0,0)};
        var actionPair=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(actionPair,Dock.Right);photoToolbar.Children.Add(actionPair);
        inspectorExport=StitchAction("导图","导出原图",(_,_)=>{
            if(lastOcrImage is null)return;
            try{
                using var memory=new MemoryStream(lastOcrImage);var decoder=BitmapDecoder.Create(memory,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var extension=decoder.CodecInfo.FileExtensions.Split(',')[0];
                var dialog=new SaveFileDialog{FileName="reader-original"+extension,Filter=$"原始图片|*{extension}"};
                if(dialog.ShowDialog(this)==true)File.WriteAllBytes(dialog.FileName,lastOcrImage);
            }catch(Exception ex){Status.Text=ex.Message;}
        });
        inspectorRetry=StitchAction("重识别","重新识别原图",RetryOriginal);
        inspectorRetry.Style=(Style)FindResource("PrimaryButton");inspectorRetry.MinHeight=26;inspectorRetry.Padding=new Thickness(9,3,9,3);inspectorRetry.FontSize=12;
        inspectorExport.MinHeight=26;inspectorExport.Padding=new Thickness(8,3,8,3);inspectorExport.FontSize=12;
        actionPair.Children.Add(inspectorExport);actionPair.Children.Add(inspectorRetry);
        var zoomBar=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        zoomBar.Children.Add(InspectorIcon("remove","缩小图片",ZoomOut));
        zoomBar.Children.Add(InspectorIcon("fit_screen","自适应视图",ResetZoom));
        zoomBar.Children.Add(InspectorIcon("add","放大图片",ZoomIn));
        photoToolbar.Children.Add(zoomBar);
        photo.Children.Add(photoToolbar);
        stitchImageDetails.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        stitchImageDetails.Margin=new Thickness(2,8,0,0);photo.Children.Add(stitchImageDetails);
        var ocrScroll=new ScrollViewer{Content=photo,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        inspectorTabPanels["ocr"]=ocrScroll;tabHost.Children.Add(ocrScroll);

        // 2. Speech & Focus Filter Tab
        var rules=new StackPanel();
        var ruleHeader=new DockPanel{Margin=new Thickness(0,0,0,10)};
        var countBadge=new Border{Child=inspectorActiveCount,Padding=new Thickness(7,2,7,2),CornerRadius=new CornerRadius(6)};
        countBadge.SetResourceReference(Border.BackgroundProperty,"LensBrush");
        inspectorActiveCount.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
        DockPanel.SetDock(countBadge,Dock.Right);ruleHeader.Children.Add(countBadge);
        var ruleTitle=new TextBlock{Text="语音过滤与阅读聚焦",FontSize=12,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
        ruleTitle.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        ruleHeader.Children.Add(ruleTitle);rules.Children.Add(ruleHeader);
        foreach(var item in new[]{("SkipLinks","link_off","跳过网址与路径","避免机械朗读长链接"),("SkipCode","code_blocks","跳过编程代码块",""),("SkipDecorations","sentiment_satisfied","跳过表情与装饰符","过滤 Markdown 标点"),("KeepInlineTerms","record_voice_over","保留行内术语","保留正文中的技术词"),("FocusSentences","center_focus_strong","朗读句子自动聚焦","非当前句降为 35% 透明度")}){
            var key=item.Item1;var row=new DockPanel();
            var toggle=StitchAssets.Switch(this,key,true,async value=>{if(updatingInspectorRules)return;var resume=reading is not null&&!paused;var start=position;CancelRead();state.ReadingPreferences=state.ReadingPreferences.Set(key,value);SaveState();UpdateInspectorSummary();if(resume)await Begin(start);else if(ReadingView.Visibility==Visibility.Visible)RenderText();});
            inspectorRules.Add(key,toggle);DockPanel.SetDock(toggle,Dock.Right);row.Children.Add(toggle);
            var symbol=StitchAssets.Icon(item.Item2,16);symbol.Margin=new Thickness(0,0,8,0);symbol.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");DockPanel.SetDock(symbol,Dock.Left);row.Children.Add(symbol);
            var labels=new StackPanel();labels.Children.Add(new TextBlock{Text=item.Item3,FontSize=13,TextWrapping=TextWrapping.Wrap});
            if(key=="SkipCode"){inspectorCodeSummary.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");labels.Children.Add(inspectorCodeSummary);}
            else{var sub=new TextBlock{Text=item.Item4,FontSize=11,TextWrapping=TextWrapping.Wrap};sub.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");labels.Children.Add(sub);}
            row.Children.Add(labels);
            var panel=new Border{Child=row,Padding=new Thickness(10,8,10,8),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,8),BorderThickness=new Thickness(1)};
            panel.SetResourceReference(Border.BackgroundProperty,"GlassBrush");panel.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
            rules.Children.Add(panel);
        }
        var note=new TextBlock{Text="过滤仅作用于语音合成；原文排版与字词定位保持对齐。text 流程块正常朗读。",FontSize=11,TextWrapping=TextWrapping.Wrap};
        note.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");
        var notePanel=new Border{Child=note,Padding=new Thickness(10),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,2,0,0)};
        notePanel.SetResourceReference(Border.BackgroundProperty,"LensBrush");rules.Children.Add(notePanel);
        var filterScroll=new ScrollViewer{Content=rules,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        inspectorTabPanels["filter"]=filterScroll;tabHost.Children.Add(filterScroll);

        // 3. Dictionary Tab (reparent DictionaryPanel content cleanly)
        if(DictionaryPanel.Child is UIElement dictContent){
            DictionaryPanel.Child=null;
            if(dictContent is Grid dictGrid&&dictGrid.Children.Count>0&&dictGrid.Children[0] is DockPanel dictHeader){
                dictGrid.Children.Remove(dictHeader);
            }
            inspectorTabPanels["dict"]=dictContent;
            tabHost.Children.Add(dictContent);
        }

        OriginalPanel.Child=root;
        SelectInspectorTab("ocr");
    }
    void UpdateInspectorSummary()
    {
        if(countedInspectorText!=Editor.Text){countedInspectorText=Editor.Text;inspectorCodeBlocks=Editor.Text.Length>12000?-1:MarkdownReading.CountProgrammingBlocks(Editor.Text);}
        inspectorActiveCount.Text=$"{inspectorRules.Values.Count(x=>x.IsChecked==true)} 项启用";
        inspectorCodeSummary.Text=state.ReadingPreferences.SkipCode?(inspectorCodeBlocks<0?"朗读时跳过代码块":$"已静音 {inspectorCodeBlocks} 个代码块"):"代码块参与朗读";
        if(inspectorExport is not null){inspectorExport.IsEnabled=lastOcrImage is not null;inspectorRetry.IsEnabled=lastOcrImage is not null&&reading is null;}
    }
}
