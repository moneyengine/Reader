using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using LightReader;

static class LongTextChecks
{
    public static Task Run(bool saved=false)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"LightReaderLongText",Guid.NewGuid()+".dat");
            try{
                var text=saved?ReaderState.Load().Text:string.Concat(Enumerable.Repeat("长文本恢复与粘贴测试。",50000));
                if(text.Length<=12000)throw new Exception("Long text fixture must exceed lightweight threshold");
                Console.WriteLine($"Testing {(saved?"saved":"synthetic")} text: {text.Length} characters");
                new ReaderState{Text=text}.Save(path);
                var watch=Stopwatch.StartNew();
                var reader=new NativeReaderWindow(path);
                Console.WriteLine($"Window constructed in {watch.ElapsedMilliseconds} ms");
                reader.Loaded+=async (_,_)=>{
                    try{
                        await reader.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                        var editor=(TextBox)reader.FindName("Editor");
                        var view=(RichTextBox)reader.FindName("ReadingView");
                        void Check(string expected){
                            if(editor.Text!=expected||!editor.IsVisible||view.IsVisible||view.Document.Blocks.Count!=0)
                                throw new Exception("Long text source/display was lost or rich rendering was used");
                            if(ReaderState.Load(path).Text!=expected)throw new Exception("Saved source differs");
                        }
                        Check(text);
                        Console.WriteLine($"PASS restored {text.Length} characters and dispatcher idle in {watch.ElapsedMilliseconds} ms");
                        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                        var paste=reader.GetType().GetMethod("PasteClipboard",flags)!;
                        editor.Focus();editor.SelectAll();watch.Restart();
                        var replacement=text+"\n末尾正文。";
                        await (Task)paste.Invoke(reader,new object[]{new DataObject(DataFormats.UnicodeText,replacement)})!;
                        await reader.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                        Check(replacement);
                        Console.WriteLine($"PASS pasted {replacement.Length} characters and dispatcher idle in {watch.ElapsedMilliseconds} ms");
                        editor.Focus();editor.Select(3,2);
                        await (Task)paste.Invoke(reader,new object[]{new DataObject(DataFormats.UnicodeText,"替换")})!;
                        Check(replacement[..3]+"替换"+replacement[5..]);
                        editor.Focus();editor.SelectAll();
                        await (Task)paste.Invoke(reader,new object[]{new DataObject(DataFormats.UnicodeText,"# 短文\n\n恢复富文本。")})!;
                        if(!view.IsVisible||editor.IsVisible||!view.Document.Blocks.OfType<Paragraph>().Any())throw new Exception("Short text rendering did not recover");
                        Console.WriteLine("PASS selection paste and return to short-text Markdown");
                        done.TrySetResult();
                    }catch(Exception ex){done.TrySetException(ex);}
                    finally{reader.Close();app.Shutdown();}
                };
                reader.Show();app.Run();
            }catch(Exception ex){done.TrySetException(ex);app.Shutdown();}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
        return done.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }
}
