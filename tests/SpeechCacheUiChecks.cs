using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using LightReader;

static class SpeechCacheUiChecks
{
    public static Task Run()
    {
        var fixture=Path.GetFullPath("artifacts/edge-natural-test.mp3");
        if(!File.Exists(fixture))throw new Exception("Run --check-edge-live first to create the MP3 fixture");
        var audio=File.ReadAllBytes(fixture);
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            var app=new Application();
            var profile=Path.Combine(Path.GetTempPath(),"LightReaderCacheUi",Guid.NewGuid()+".dat");
            var text="开头的正文。\n\n| 项目 | 数值 |\n| --- | --- |\n| 测试 | 123 |\n\n表格之后的正文。"+string.Concat(Enumerable.Repeat("后续正文继续正常朗读。",30));
            new ReaderState{Text=text}.Save(profile);
            var window=new NativeReaderWindow(profile);
            window.Loaded+=async (_,_)=>{
                try{
                    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                    T Find<T>(string name) where T:class=>(T)window.FindName(name);
                    object? Field(string name)=>window.GetType().GetField(name,flags)!.GetValue(window);
                    void Set(string name,object? value)=>window.GetType().GetField(name,flags)!.SetValue(window,value);
                    void Assert(bool value,string message){if(!value)throw new Exception(message);}
                    async Task Until(Func<bool> check){var watch=Stopwatch.StartNew();while(!check()){if(watch.Elapsed>TimeSpan.FromSeconds(5))throw new Exception("UI state timed out: "+Find<TextBlock>("Status").Text);await Task.Delay(15);}}
                    var voice=(VoiceChoice)Find<VoicePicker>("Voice").SelectedItem;
                    var settings=(Settings)Field("settings")!;
                    Find<Slider>("Volume").Value=0;
                    var key=new SpeechAudioKey(text,SpeechText.Filter(text,new()),voice.Id,Find<Slider>("Rate").Value,Find<Slider>("Pitch").Value,settings.EdgePython);
                    int count=0;
                    using var session=new SpeechAudioSession(key,(List<int>)Field("speechBoundaries")!,(_,_)=>{
                        Interlocked.Increment(ref count);return Task.FromResult(new EdgeAudio(audio,new[]{new SpeechMark(0,0,1)}));
                    });
                    Set("speechSession",session);
                    var first=(Task)window.GetType().GetMethod("Begin",flags)!.Invoke(window,new object[]{0})!;
                    await Until(()=>Field("player") is not null&&count==session.Segments.Count);
                    var tableStart=text.IndexOf("表格之后",StringComparison.Ordinal);
                    var view=Find<RichTextBox>("ReadingView");
                    var button=view.Document.Blocks.OfType<BlockUIContainer>().Select(x=>x.Child).OfType<Button>().Single();
                    var before=count;var old=Field("reading");var watch=Stopwatch.StartNew();
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Until(()=>!ReferenceEquals(old,Field("reading"))&&Field("player") is not null&&(int)Field("position")!>=tableStart);
                    Assert(ReferenceEquals(session,Field("speechSession"))&&count==before,"Table button did not reuse existing audio session");
                    Console.WriteLine($"PASS actual table button starts cached audio in {watch.ElapsedMilliseconds} ms without synthesis");
                    old=Field("reading");Set("contextPosition",tableStart+4);
                    var menu=view.ContextMenu.Items.OfType<MenuItem>().First(x=>x.Header?.ToString()=="从这里开始朗读");
                    menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    await Until(()=>!ReferenceEquals(old,Field("reading"))&&Field("player") is not null&&(int)Field("position")!>=tableStart+4);
                    Assert(count==before+1&&ReferenceEquals(session,Field("speechSession")),"Context action regenerated later cached segments");
                    Find<Slider>("Volume").Value=.01;Find<Slider>("Volume").Value=0;
                    Assert(ReferenceEquals(session,Field("speechSession")),"Volume invalidated cached synthesis");
                    Find<Button>("StopButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await first;
                    Assert(Field("reading") is null&&Field("player") is null,"Old playback survived stop/jump");
                    var replay=(Task)window.GetType().GetMethod("Begin",flags)!.Invoke(window,new object[]{tableStart})!;
                    await Until(()=>Field("player") is not null);
                    Assert(count==before+1,"Stop discarded completed audio");
                    Find<Button>("StopButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await replay;
                    Find<TextBox>("Editor").Text="替换正文。";
                    Assert(Field("speechSession") is null,"Text replacement retained obsolete session");
                    Console.WriteLine("PASS actual context-menu suffix-only generation, volume reuse, stop/replay cache and text invalidation");
                    done.TrySetResult();
                }catch(Exception ex){done.TrySetException(ex);}
                finally{window.Close();}
            };
            app.Run(window);
        });thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
        return done.Task.WaitAsync(TimeSpan.FromSeconds(25));
    }
}
