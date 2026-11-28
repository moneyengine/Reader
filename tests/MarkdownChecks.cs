using LightReader;
using System.Windows.Documents;
using System.Windows.Media;

static class MarkdownChecks
{
    public static void Run(){
        Exception? failure=null;
        var thread=new Thread(()=>{try{
            _=new System.Windows.Application();
            foreach(var weight in new[]{System.Windows.FontWeights.Normal,System.Windows.FontWeights.Bold}){
                var visual=new DrawingVisual();
                using(var drawing=visual.RenderOpen())drawing.DrawText(new FormattedText("同一扇门 English",System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),System.Windows.FlowDirection.LeftToRight,new Typeface(StitchAssets.Body,System.Windows.FontStyles.Normal,weight,System.Windows.FontStretches.Normal),17,Brushes.Black,1),new System.Windows.Point());
                IEnumerable<GlyphRunDrawing> Glyphs(Drawing drawing){if(drawing is GlyphRunDrawing glyph)yield return glyph;else if(drawing is DrawingGroup group)foreach(var child in group.Children)foreach(var nested in Glyphs(child))yield return nested;}
                var glyphs=Glyphs(visual.Drawing).ToList();
                if(!glyphs.Any(g=>g.GlyphRun.GlyphTypeface.FontUri.ToString().Contains("msyh",StringComparison.OrdinalIgnoreCase))||!glyphs.Any(g=>g.GlyphRun.GlyphTypeface.FontUri.ToString().Contains("Assets/Fonts",StringComparison.OrdinalIgnoreCase)))throw new Exception("Mixed text did not resolve to Microsoft YaHei and packaged Source Sans 3: "+string.Join(", ",glyphs.Select(g=>g.GlyphRun.GlyphTypeface.FontUri)));
            }
            Console.WriteLine("PASS actual Chinese/English glyphs use Microsoft YaHei and Source Sans 3, normal and bold at 17px");
            var runs=new List<(int Start,int Length,Run Run)>();
            var text="# 标题\n\n**加粗** 和 `代码`。\n\n- 第一条\n- 第二条\n\n> 引用\n\n[链接](https://example.com)";
            var doc=MarkdownReading.Render(text,18,Brushes.Black,_=>{},runs);
            if(!MarkdownReading.IsMarkdown(text)||!MarkdownReading.IsMarkdown("普通正文中的 **重点**。")||MarkdownReading.IsMarkdown("普通正文。\n下一行没有格式。"))throw new Exception("Markdown paste detection incorrect");
            if(!doc.Blocks.OfType<System.Windows.Documents.List>().Any()||!runs.Any(x=>x.Run.Text=="标"))throw new Exception("Markdown blocks missing");
            foreach(var run in runs)if(text.Substring(run.Start,run.Length)!=run.Run.Text)throw new Exception("Markdown source mapping incorrect: "+run.Run.Text);
            var sample="上限为3。"+new string(' ',400)+"因此，这十秒不能取消。";
            var chunks=TextChunks.Split(sample,150,true).ToArray();
            if(chunks.Length!=1||string.Concat(chunks)!=sample)throw new Exception("Filtered blanks still split sentence at punctuation");
            Console.WriteLine("PASS Markdown headings/emphasis/code/lists/quotes/links and original offsets; long filtered gap after numeric sentence");
            var codeText="正文。\n\n```hlsl\nfloat value = 1;\n```\n\n```text\n发现问题\n↓\n修复问题\n```\n\n继续正文。";
            var codeRuns=new List<(int Start,int Length,Run Run)>();var blocks=MarkdownReading.Render(codeText,18,Brushes.Black,_=>{},codeRuns);
            if(MarkdownReading.CountProgrammingBlocks(codeText)!=1)throw new Exception("Text flow counted as programming code");
            var labels=blocks.Blocks.OfType<Section>().SelectMany(section=>section.Blocks.OfType<Paragraph>()).SelectMany(p=>p.Inlines.OfType<Run>()).Where(run=>run.Tag as string=="code-label").ToList();
            if(labels.Count!=2||!labels[0].Text.Contains("已跳过")||!labels[1].Text.Contains("正常朗读"))throw new Exception("Code/flow header status wrong");
            foreach(var entry in codeRuns)if(codeText.Substring(entry.Start,entry.Length)!=entry.Run.Text)throw new Exception("Code headers damaged source mapping");
            Console.WriteLine("PASS code language/status headers, text flow status, programming count and exact source run offsets");
            var tableText="| A | B | C |\n| :--- | :---: | ---: |\n| repeated | **重复** | 1 |\n| repeated | | 2 |";
            var tableRuns=new List<(int Start,int Length,Run Run)>();var tableDocument=MarkdownReading.Render(tableText,18,Brushes.Black,_=>{},tableRuns);
            if(!MarkdownReading.IsMarkdown(tableText))throw new Exception("Pipe table not recognized as Markdown");
            var table=tableDocument.Blocks.OfType<Table>().Single();
            if(table.Columns.Count!=3||table.RowGroups.Single().Rows.Count!=3)throw new Exception("Table/empty cell structure incorrect");
            var mapping=new ReadingDocument(tableDocument,tableText,tableRuns);
            foreach(var entry in tableRuns)if(tableText.Substring(entry.Start,entry.Length)!=entry.Run.Text||mapping.SourcePosition(tableDocument,entry.Run.ContentStart)!=entry.Start)throw new Exception("Table original offsets incorrect for repeated content");
            Console.WriteLine("PASS pipe tables, empty cells, repeated text, emphasis, alignment and exact source mappings");
            var report="17:28:13 的汇总为：\n| 项目 | 数量 |\n|---|---:|\n| 起始场上盒子 | 0 |\n| 新增登记 | 19 |\n| 本功能提交清理 | 16 |\n| 当前有效盒子 | 3 |\n| 已确认销毁事件 | 12 |\n| 外部移除 | 0 |\n\n**19 - 16 = 3，数量对得上。**";
            var reportRuns=new List<(int Start,int Length,Run Run)>();var reportDoc=MarkdownReading.Render(report,17,Brushes.Black,_=>{},reportRuns);
            if(reportDoc.Blocks.OfType<Table>().SingleOrDefault()?.RowGroups.Single().Rows.Count!=7)throw new Exception("Table adjacent to introductory paragraph was not rendered");
            foreach(var entry in reportRuns)if(report.Substring(entry.Start,entry.Length)!=entry.Run.Text)throw new Exception("Adjacent table source offsets changed");
            var reportMap=new ReadingDocument(reportDoc,report,reportRuns);
            foreach(var entry in reportRuns)if(reportMap.SourcePosition(reportDoc,entry.Run.ContentStart)!=entry.Start)throw new Exception("Adjacent table caret/source mapping incorrect");
            foreach(var variant in new[]{report.Replace("\n","\r\n"),"前置正文。\n\n"+report}){
                var variantRuns=new List<(int Start,int Length,Run Run)>();var variantDoc=MarkdownReading.Render(variant,17,Brushes.Black,_=>{},variantRuns);
                if(variantDoc.Blocks.OfType<Table>().Count()!=1)throw new Exception("Adjacent table with CRLF/prefix failed");
                foreach(var entry in variantRuns)if(variant.Substring(entry.Start,entry.Length)!=entry.Run.Text)throw new Exception("CRLF/prefix offsets lost");
            }
            var fenced="```text\n"+report+"\n```";
            if(MarkdownReading.Render(fenced,17,Brushes.Black,_=>{},new()).Blocks.OfType<Table>().Any())throw new Exception("Table-like text flow was converted to a table");
            Console.WriteLine("PASS screenshot table directly after introductory paragraph, seven rows and exact source offsets");
            foreach(var variant in new[]{report,report.Replace("\n","\r\n"),"前置正文。\n\n"+report}){
                int clicked=-1;
                var rendered=MarkdownReading.Render(variant,17,Brushes.Black,start=>clicked=start,new());
                var button=rendered.Blocks.OfType<BlockUIContainer>().Select(x=>x.Child).OfType<System.Windows.Controls.Button>().Single();
                button.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if(clicked!=variant.IndexOf("**19",StringComparison.Ordinal))throw new Exception("Table button did not start after table: "+clicked);
            }
            var terminal=MarkdownReading.Render(tableText,17,Brushes.Black,_=>{},new());
            if(terminal.Blocks.OfType<BlockUIContainer>().Select(x=>x.Child).OfType<System.Windows.Controls.Button>().Single().IsEnabled)throw new Exception("Terminal table button should not replay the last table character");
            Console.WriteLine("PASS table buttons start after tables with LF/CRLF/prefix; terminal table action disabled");
        }catch(Exception ex){failure=ex;}});thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(failure is not null)throw failure;
    }
}
