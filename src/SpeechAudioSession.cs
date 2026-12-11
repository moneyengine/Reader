namespace LightReader;

public sealed record SpeechSegment(int Start,string Text)
{
    public int End=>Start+Text.Length;
}

public sealed record SpeechAudioKey(string Source,string Filtered,string Voice,double Rate,double Pitch,string? Python);

// One document/settings snapshot. Playback cancellation must not cancel shared
// synthesis: a seek can attach to the same in-flight request.
public sealed class SpeechAudioSession : IDisposable
{
    sealed class Entry
    {
        public readonly TaskCompletionSource<EdgeAudio> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public long Access;
        public long Bytes;
    }
    readonly object sync=new();
    readonly Dictionary<SpeechSegment,Entry> cache=new();
    readonly SemaphoreSlim generationSlots=new(2);
    readonly CancellationTokenSource lifetime=new();
    readonly CancellationToken token;
    readonly Func<string,CancellationToken,Task<EdgeAudio>> generate;
    readonly long byteLimit;
    readonly int entryLimit;
    long clock,bytes;
    bool disposed,prefetching;
    int prefetchStart,prefetchVersion;
    public SpeechAudioKey Key {get;}
    public IReadOnlyList<SpeechSegment> Segments {get;}

    public SpeechAudioSession(SpeechAudioKey key,IEnumerable<int> boundaries,
        Func<string,CancellationToken,Task<EdgeAudio>> generate,long byteLimit=32*1024*1024,int entryLimit=256)
    {
        Key=key;this.generate=generate;this.byteLimit=byteLimit;this.entryLimit=entryLimit;token=lifetime.Token;
        var segments=new List<SpeechSegment>();int offset=0;
        foreach(var end in boundaries.Append(key.Filtered.Length).Where(x=>x>0&&x<=key.Filtered.Length).Distinct().Order()){
            foreach(var chunk in TextChunks.Split(key.Filtered[offset..end],150,true)){
                if(SpeechText.HasWords(chunk))segments.Add(new(offset,chunk));
                offset+=chunk.Length;
            }
        }
        Segments=segments.AsReadOnly();
    }
    public IEnumerable<SpeechSegment> From(int start)
    {
        foreach(var segment in Segments){
            if(segment.End<=start)continue;
            var part=start>segment.Start?new SpeechSegment(start,segment.Text[(start-segment.Start)..]):segment;
            if(SpeechText.HasWords(part.Text))yield return part;
        }
    }
    public Task<EdgeAudio> Get(SpeechSegment segment,CancellationToken waitToken=default)
    {
        waitToken.ThrowIfCancellationRequested();
        lock(sync){
            ObjectDisposedException.ThrowIf(disposed,this);
            if(!cache.TryGetValue(segment,out var entry)){
                entry=new Entry();cache.Add(segment,entry);
                // Observe failures even when a canceled player was the only waiter.
                _=entry.Completion.Task.ContinueWith(t=>{_ = t.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
                _=Task.Run(()=>Generate(segment,entry));
            }
            entry.Access=++clock;
            return entry.Completion.Task.WaitAsync(waitToken);
        }
    }
    async Task Generate(SpeechSegment segment,Entry entry)
    {
        // Do not invoke the backend under the cache lock or on the UI dispatcher.
        await Task.Yield();
        try{
            await generationSlots.WaitAsync(token).ConfigureAwait(false);
            EdgeAudio audio;
            try{audio=await generate(segment.Text,token).ConfigureAwait(false);}
            finally{generationSlots.Release();}
            token.ThrowIfCancellationRequested();
            lock(sync){
                if(disposed)throw new OperationCanceledException(token);
                entry.Bytes=audio.Mp3.LongLength+audio.Marks.Count*32L;bytes+=entry.Bytes;
                entry.Completion.TrySetResult(audio);
                // In-flight entries remain shared; evict only completed LRU audio.
                while(bytes>byteLimit||cache.Count>entryLimit){
                    var victim=cache.Where(x=>x.Value.Completion.Task.IsCompletedSuccessfully).OrderBy(x=>x.Value.Access).FirstOrDefault();
                    if(victim.Value is null)break;
                    bytes-=victim.Value.Bytes;cache.Remove(victim.Key);
                }
            }
        }catch(Exception ex){
            lock(sync){if(cache.TryGetValue(segment,out var current)&&ReferenceEquals(current,entry))cache.Remove(segment);}
            if(ex is OperationCanceledException)entry.Completion.TrySetCanceled(token);
            else entry.Completion.TrySetException(ex);
        }
    }
    public void PrefetchFrom(int start)
    {
        lock(sync){
            if(disposed)return;
            prefetchStart=start;prefetchVersion++;
            if(prefetching)return;
            prefetching=true;_=Task.Run(Prefetch);
        }
    }
    async Task Prefetch()
    {
        await Task.Yield();
        int version=-1;
        try{
            while(true){
                int start;
                lock(sync){if(disposed)return;version=prefetchVersion;start=prefetchStart;}
                foreach(var segment in Segments.Where(x=>x.End>start)){
                    lock(sync){
                        if(disposed)return;
                        if(version!=prefetchVersion)break;
                        // Bound speculative generation as well as resident audio.
                        if(bytes>=byteLimit*3/4||cache.Count>=entryLimit/2)return;
                    }
                    try{await Get(segment,token).ConfigureAwait(false);}
                    catch(OperationCanceledException){return;}
                    catch{ /* Foreground retries a failed segment on demand. */ }
                }
                lock(sync){if(version==prefetchVersion)return;}
            }
        }finally{
            lock(sync){
                prefetching=false;
                if(!disposed&&version!=prefetchVersion){prefetching=true;_=Task.Run(Prefetch);}
            }
        }
    }
    public void Dispose()
    {
        lock(sync){if(disposed)return;disposed=true;cache.Clear();bytes=0;}
        lifetime.Cancel();lifetime.Dispose();
    }
    public void SuspendPrefetch()
    {
        lock(sync){prefetchStart=Key.Filtered.Length;prefetchVersion++;}
    }
}
