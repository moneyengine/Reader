using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LightReader;

public partial class NativeReaderWindow
{
    readonly TextBlock voiceTileTitle=new(){FontFamily=StitchAssets.Heading,FontSize=13,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly TextBlock voiceTileDescription=new(){FontFamily=StitchAssets.Heading,FontSize=11,TextTrimming=TextTrimming.CharacterEllipsis};
    void BuildStitchVoiceTile()
    {
        Unparent(Engine);Engine.Width=double.NaN;Engine.Height=30;Engine.MinHeight=28;
        Engine.Visibility=Visibility.Collapsed;Voice.ProviderElement=null;
        var tile=new Grid();tile.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28)});tile.ColumnDefinitions.Add(new ColumnDefinition());tile.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
        var symbol=StitchAssets.Icon("mic",15);symbol.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");var mark=new Border{Child=symbol,Width=24,Height=24,CornerRadius=new CornerRadius(7),HorizontalAlignment=HorizontalAlignment.Left};mark.SetResourceReference(Border.BackgroundProperty,"LensBrush");tile.Children.Add(mark);
        voiceTileTitle.FontSize=12;voiceTileTitle.VerticalAlignment=VerticalAlignment.Center;voiceTileTitle.Margin=new Thickness(2,0,4,0);Grid.SetColumn(voiceTileTitle,1);tile.Children.Add(voiceTileTitle);
        var arrow=StitchAssets.Icon("expand_more",15);arrow.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");Grid.SetColumn(arrow,2);tile.Children.Add(arrow);
        Voice.SelectionContent=tile;Voice.Style=(Style)FindResource("StitchVoicePicker");Voice.Height=32;Voice.MinHeight=30;Voice.Margin=new Thickness(0);
        RefreshVoiceTile();
    }
    void RefreshVoiceTile()
    {
        var voice=Voice.SelectedItem as VoiceChoice;
        var shortName=voice?.Name.Split(" · ",StringSplitOptions.None)[0]??"选择音色";
        var metadata=(onlineVoices??EdgeTtsClient.Catalogue.ToList()).FirstOrDefault(x=>x.Id==voice?.Id);
        voiceTileTitle.Text=shortName+(metadata is null?"":$" · {metadata.Locale}");
        voiceTileDescription.Text=$"{(metadata?.Gender=="Female"?"女声":metadata?.Gender=="Male"?"男声":"自然语音")} · 微软在线神经语音";
        Voice.ToolTip=(voice?.Name??"请选择音色")+"\n"+voiceTileDescription.Text;
    }
}
