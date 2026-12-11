using System.Collections.Concurrent;
using System.Windows.Documents;
using System.Windows.Media;
using LightReader;

static class SpeechAudioSessionChecks
{
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
    static SpeechAudioKey Key(string text)=>new(text,text,"test-voice",1,1,null);
    public static async Task Run()
    {
        // Use the real Markdown renderer's boundary, including a table without
        // a preceding blank line (handled by its paragraph-reparse path).
        const string tableText="前文。\n| 项目 | 数值 |\n| --- | --- |\n| 中文 | 123 |\n\n表格之后的正文。再往后继续朗读。";
        var boundaries=new List<int>();var runs=new List<(int Start,int Length,Run Run)>();
        MarkdownReading.Render(tableText,18,Brushes.Black,_=>{},runs,speechBoundaries:boundaries);
        var tableStart=tableText.IndexOf("表格之后",StringComparison.Ordinal);
        Assert(boundaries.Contains(tableStart),"Renderer failed to export exact table action boundary");
        var calls=new ConcurrentDictionary<string,int>();
        Task<EdgeAudio> Generate(string text,CancellationToken ct){ct.ThrowIfCancellationRequested();calls.AddOrUpdate(text,1,(_,count)=>count+1);return Task.FromResult(new EdgeAudio(new byte[32],new[]{new SpeechMark(0,0,1)}));}
        using(var session=new SpeechAudioSession(Key(tableText),boundaries,Generate)){
            Assert(session.Segments.Any(x=>x.Start==tableStart),"Table jump splits inside a canonical segment");
            foreach(var segment in session.Segments)await session.Get(segment);
            int total=calls.Values.Sum();
            foreach(var segment in session.From(tableStart))await session.Get(segment);
            Assert(calls.Values.Sum()==total,"Cached table jump made a new synthesis request");
            var suffix=session.From(tableStart+2).ToArray();
            Assert(suffix[0].Start==tableStart+2&&suffix[0].End==session.From(tableStart).First().End,"Right-click shifted later segment boundaries");
            foreach(var segment in suffix)await session.Get(segment);
            Assert(calls.Values.Sum()==total+1,"Right-click regenerated more than the unfinished first segment");
            foreach(var segment in suffix)await session.Get(segment);
            Assert(calls.Values.Sum()==total+1,"Repeated suffix jump was not cached");
        }
        Console.WriteLine("PASS actual table boundary, zero-request cached table jump, suffix-only synthesis and repeated suffix reuse");

        var text=string.Concat(Enumerable.Range(0,8).Select(i=>$"第{i}段。"+new string((char)('甲'+i),145)+"。"));
        var requests=new ConcurrentDictionary<string,int>();
        using(var session=new SpeechAudioSession(Key(text),Array.Empty<int>(),async (part,ct)=>{
            requests.AddOrUpdate(part,1,(_,n)=>n+1);await Task.Delay(5,ct);return new(new byte[32],Array.Empty<SpeechMark>());
        })){
            await session.Get(session.Segments[0]);session.PrefetchFrom(session.Segments[0].End);
            var deadline=DateTime.UtcNow.AddSeconds(3);
            while(requests.Count<session.Segments.Count&&DateTime.UtcNow<deadline)await Task.Delay(10);
            foreach(var segment in session.Segments)await session.Get(segment);
            Assert(requests.Count==session.Segments.Count&&requests.Values.All(x=>x==1),"Background generation failed to prepare/deduplicate the document");
            Assert(session.From(20).Skip(1).SequenceEqual(session.Segments.Skip(1)),"Right-click shifted the rest of the plan");
        }
        Console.WriteLine("PASS background sequential generation, shared prefetch and fixed full-document segmentation");

        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource<EdgeAudio>(TaskCreationOptions.RunContinuationsAsynchronously);int count=0;
        using(var session=new SpeechAudioSession(Key("同一段文字。"),Array.Empty<int>(),async (_,ct)=>{
            Interlocked.Increment(ref count);entered.TrySetResult();return await release.Task.WaitAsync(ct);
        })){
            using var player=new CancellationTokenSource();
            var first=session.Get(session.Segments[0],player.Token);await entered.Task;
            player.Cancel();
            try{await first;throw new Exception("Old player wait was not canceled");}catch(OperationCanceledException){}
            var jumped=session.Get(session.Segments[0]);
            release.SetResult(new(new byte[20],Array.Empty<SpeechMark>()));await jumped;
            Assert(count==1,"Seek canceled/restarted shared in-flight synthesis");
        }
        Console.WriteLine("PASS jump cancels old playback wait while reusing the in-flight synthesis");

        int attempts=0;
        using(var session=new SpeechAudioSession(Key("失败重试。"),Array.Empty<int>(),(_,_)=>{
            if(Interlocked.Increment(ref attempts)==1)throw new InvalidOperationException("injected failure");
            return Task.FromResult(new EdgeAudio(new byte[20],Array.Empty<SpeechMark>()));
        })){
            try{await session.Get(session.Segments[0]);throw new Exception("Expected backend failure");}catch(InvalidOperationException){}
            await session.Get(session.Segments[0]);Assert(attempts==2,"Fault poisoned the cache");
        }
        int limitedCalls=0;
        using(var session=new SpeechAudioSession(Key(text),Array.Empty<int>(),(_,_)=>{
            Interlocked.Increment(ref limitedCalls);return Task.FromResult(new EdgeAudio(new byte[64],Array.Empty<SpeechMark>()));
        },byteLimit:100,entryLimit:2)){
            await session.Get(session.Segments[0]);await session.Get(session.Segments[1]);await session.Get(session.Segments[0]);
            Assert(limitedCalls==3,"Compressed audio memory limit failed to evict old entries");
        }
        var canceled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed=new SpeechAudioSession(Key("取消整个文档。"),Array.Empty<int>(),async (_,ct)=>{
            started.SetResult();try{await Task.Delay(Timeout.Infinite,ct);}catch(OperationCanceledException){canceled.TrySetResult();throw;}
            return new(Array.Empty<byte>(),Array.Empty<SpeechMark>());
        });
        var pending=disposed.Get(disposed.Segments[0]);await started.Task;disposed.Dispose();await canceled.Task;
        try{await pending;throw new Exception("Disposed session completed audio");}catch(OperationCanceledException){}
        Console.WriteLine("PASS failed request retry, bounded cache eviction and document/settings disposal cancels generation");
    }
}
