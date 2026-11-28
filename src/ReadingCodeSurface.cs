using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace LightReader;

// A drawing brush keeps the code inside the editable FlowDocument, rather than
// moving it to an embedded editor that would break selection and source mapping.
public static class ReadingCodeSurface
{
    public static DrawingBrush Create()=>new(){Stretch=Stretch.Fill};
    public static void Update(FlowDocument document,double width)
    {
        // Native hit-test messages must not re-enter the formatter while querying
        // character geometry. Apply brush changes only after all queries finish.
        using var processing=document.Dispatcher.DisableProcessing();
        var changes=new List<(DrawingBrush Brush,GeometryDrawing Drawing)>();
        void Visit(BlockCollection blocks){foreach(var block in blocks){
            if(block is Section section){
                if(section.Tag as string=="code-surface"&&section.Background is DrawingBrush brush){
                    var paragraphs=section.Blocks.OfType<Paragraph>().ToList();
                    var firstRun=paragraphs.FirstOrDefault()?.Inlines.OfType<Run>().FirstOrDefault();
                    var lastRun=paragraphs.LastOrDefault()?.Inlines.OfType<Run>().LastOrDefault()??firstRun;
                    if(firstRun is null||lastRun is null)continue;
                    var first=firstRun.ContentStart.GetCharacterRect(LogicalDirection.Forward);
                    var last=lastRun.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
                    if(first.IsEmpty||last.IsEmpty)continue;
                    var w=Math.Max(1,width-document.PagePadding.Left-document.PagePadding.Right-section.Margin.Left-section.Margin.Right);
                    var h=Math.Max(1,last.Bottom-first.Top+section.Padding.Top+section.Padding.Bottom);
                    var fill=section.TryFindResource("ReaderCodeBackgroundBrush") as Brush??Brushes.WhiteSmoke;
                    var border=section.TryFindResource("ReaderCodeBorderBrush") as Brush??Brushes.LightGray;
                    if(brush.Drawing is GeometryDrawing old&&old.Geometry.Bounds.Width==w-1&&old.Geometry.Bounds.Height==h-1&&old.Brush==fill&&old.Pen?.Brush==border)continue;
                    changes.Add((brush,new GeometryDrawing(fill,new Pen(border,1),new RectangleGeometry(new Rect(.5,.5,w-1,h-1),8,8))));
                }
                Visit(section.Blocks);
            }else if(block is System.Windows.Documents.List list){foreach(var item in list.ListItems)Visit(item.Blocks);}
            else if(block is Table table){foreach(var group in table.RowGroups)foreach(var row in group.Rows)foreach(var cell in row.Cells)Visit(cell.Blocks);}
        }}
        if(width>0&&double.IsFinite(width))Visit(document.Blocks);
        foreach(var change in changes)change.Brush.Drawing=change.Drawing;
    }
}
