using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        sealed class PreparedNotes
        {public RhythmSession session;public LiveNote[] drawing;public double firstNote;public InfinityCreating.VscChart chart;public InfinityCreating.VsmTimeline timeline;}
        Task<PreparedNotes> preparedNotes;
        string preparedIdentity="",wantedAudio="",preparedAudio="",stableSelection="";
        double prepareDue;
        AudioClip preparedClip;
        UnityWebRequest preparationRequest;
        Exception preparationError;
        int audioPreparationTicket;
        void UpdatePreparedSong()
        {
            string identity=Chart.file+"/"+mirror+"/"+profile.speed.ToString("F1",System.Globalization.CultureInfo.InvariantCulture);
            if(identity!=stableSelection){stableSelection=identity;prepareDue=Time.unscaledTimeAsDouble+.18;}
            if(Time.unscaledTimeAsDouble>=prepareDue)StartSongPreparation();
        }
        void StartSongPreparation()
        {
            if(catalog==null || songIndex<0 || songIndex>=catalog.songs.Length)return;
            string identity=Chart.file+"/"+mirror+"/"+profile.speed.ToString("F1",System.Globalization.CultureInfo.InvariantCulture);
            if(identity!=preparedIdentity)
            {
                if(preparedNotes?.IsFaulted==true){var observed=preparedNotes.Exception;}
                preparedIdentity=identity;preparationError=null;
                string path=Path.Combine(Root,Chart.playCacheFile);bool flip=mirror;
                string tempoPath=Path.Combine(Root,Chart.icTempoFile),timelinePath=Path.Combine(Root,Chart.icTimelineFile);
                double initialBpm=Chart.initialBpm,speed=profile.speed;
                preparedNotes=Task.Run(()=>
                {
                    var data=PlayCache.Read(path);
                    var result=new PreparedNotes{session=new RhythmSession(data.notes,flip),firstNote=double.PositiveInfinity};
                    if(result.session.TotalUnits!=data.scoringNotes)throw new InvalidDataException("Chart scoring count mismatch");
                    result.drawing=GameplayLayout.DrawOrder(result.session.Notes);
                    foreach(var n in data.notes)result.firstNote=Math.Min(result.firstNote,n.time);
                    result.chart=InfinityCreating.VscParser.ParseFile(tempoPath);
                    result.timeline=InfinityCreating.VsmTimeline.Load(timelinePath,result.chart,initialBpm,speed);
                    return result;
                });
                // Superseded selections can fail after we replace their task.
                // Observe those faults without touching Unity from the worker.
                preparedNotes.ContinueWith(task=>{var observed=task.Exception;},TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously);
            }
            if(wantedAudio!=AudioKey)
            {
                wantedAudio=AudioKey;preparationError=null;int ticket=++audioPreparationTicket;preparationRequest?.Abort();
                StartCoroutine(new GuardedEnumerator(PrepareAudio(wantedAudio,ticket),()=>ticket==audioPreparationTicket,e=>preparationError=e));
            }
            // Sampling the jacket before committing the transition removes that
            // work from its first frame; Reset reuses the prepared RGB buffer.
            if(art.TryGetValue("song_"+JacketKey+"_0",out var jacket))nativeBackground?.PrepareJacket(jacket);
        }
        IEnumerator PrepareAudio(string key,int ticket)
        {
            using(var request=UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.Combine(Root,"Audio",key+".ogg")).AbsoluteUri,AudioType.OGGVORBIS))
            {
                ((DownloadHandlerAudioClip)request.downloadHandler).streamAudio=true;
                preparationRequest=request;request.timeout=30;
                try
                {
                    yield return request.SendWebRequest();
                    if(ticket!=audioPreparationTicket)yield break;
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    var clip=DownloadHandlerAudioClip.GetContent(request);
                    if(clip==null || clip.length<=0)throw new IOException("Audio could not be decoded");
                    if(preparedClip!=null && preparedClip!=songClip)Destroy(preparedClip);
                    preparedClip=clip;preparedAudio=key;
                }
                finally{if(preparationRequest==request)preparationRequest=null;}
            }
        }
        void DisposeSongPreparation()
        {
            audioPreparationTicket++;preparationRequest?.Abort();
            if(preparedClip!=null && preparedClip!=songClip)Destroy(preparedClip);
            if(preparedNotes?.IsFaulted==true){var observed=preparedNotes.Exception;}
        }
    }
}
