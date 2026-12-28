using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace DistanceWalk {
    public sealed partial class WalkRoom {
        // Per-friend opt-in lives in the diary. A visit exists only while this
        // particular lamp is held in focus. No microphone or compass data leaves.
        [Serializable] sealed class ListeningResult { public bool together=false; public string echo=""; }
        Light sharedLight;
        bool hasFocus=true,mutualBusy;
        string visitId,queuedEcho,lastEcho;
        double nextBeat,heardUntil,mutualRetry,allowTap;
        float duetLevel,echoLight;
        PublicProject sharedProject;

        bool MutualAllowed(Light light){
            if(light==null||!hasSession||!hasFocus||!CanHear||page!=Page.Far||spread||syncError)return false;
            string id=light.original.linkId;
            if(string.IsNullOrEmpty(id)||FindPeer(id)==null)return false;
            foreach(var c in diary.contacts)if(c.id==id)return c.mutual;
            return false;
        }
        bool Responding(Light light)=>light!=null&&sharedLight==light&&visitId!=null&&
            duetLevel>.4f&&Now<heardUntil&&light.gaze>=ListenTime&&MutualAllowed(light);
        bool TryReply(Light light){
            if(!Responding(light))return false;
            if(Now>=allowTap){
                queuedEcho=Guid.NewGuid().ToString();
                allowTap=Now+1.15;nextBeat=0;
            }
            return true;
        }
        void VoiceLevel(Light light,float k,bool reply=false){
            var station=light.s;
            var music=station.Music;
            music.answerVoice=library.Find(diary.origin).voice;
            music.together=k;
            if(reply)music.pulse++;
            if(station.group!=null){
                var track=station.group.tracks[station.seat];
                track.answerVoice=music.answerVoice;
                track.together=k;
                if(reply)track.pulse++;
            }
        }
        void LeaveMutual(){
            if(sharedLight!=null)VoiceLevel(sharedLight,0);
            visitId=queuedEcho=null;heardUntil=0;sharedLight=null;duetLevel=echoLight=0;
        }
        void Hear(ListeningResult data,double requested){
            // 从发出请求的时刻开始计时。慢网络下，迟到的肯定答复不应让已经离开的人重新出现。
            heardUntil=data.together?requested+3.4:0;
            if(data.together&&Now<heardUntil&&!string.IsNullOrEmpty(data.echo)&&data.echo!=lastEcho){
                lastEcho=data.echo;
                echoLight=1;
                VoiceLevel(sharedLight,Mathf.Max(duetLevel,.35f),true);
            }
        }
        void UpdateMutual(float dt){
            bool listening=focus!=null&&focus.gaze>=ListenTime&&MutualAllowed(focus)&&Now>=mutualRetry;
            if(!listening){
                visitId=queuedEcho=null;heardUntil=0;
            }else if(visitId==null||sharedLight!=focus){
                if(sharedLight!=focus)LeaveMutual();
                sharedLight=focus;visitId=Guid.NewGuid().ToString();nextBeat=allowTap=0;
            }
            if(sharedLight==null)return;
            // 此刻仍在听、而且上一次匹配还没过期，才让本地第二声部进入。
            // 网络消息只触发变化，淡入淡出由每一帧的 dt 控制，所以不会跟着轮询跳变。
            bool matched=listening&&Now<heardUntil;
            duetLevel=Mathf.MoveTowards(duetLevel,matched?1:0,dt/(matched?2.5f:1.9f));
            echoLight=Mathf.MoveTowards(echoLight,0,dt*.72f);
            VoiceLevel(sharedLight,Mathf.SmoothStep(0,1,duetLevel));
            if(!listening&&duetLevel<=0){LeaveMutual();return;}
            if(listening&&!testing&&!mutualBusy&&Now>=nextBeat&&bearer!=""&&Time.realtimeSinceStartup<tokenUntil){
                if(sharedProject==null){
                    var file=Resources.Load<TextAsset>("DistanceSupabase");
                    if(file)sharedProject=Decode<PublicProject>(file.text);
                }
                if(sharedProject!=null&&ValidProject(sharedProject))
                    StartCoroutine(VisitPeer(sharedLight.original.linkId,visitId));
            }
        }
        // Keep these short requests separate from location sync and invitation UI.
        // On interruption an old response cannot attach to the next visit.
        IEnumerator VisitPeer(string link,string visit){
            mutualBusy=true;
            try{
                string prefix="{\"target\":\""+Guid.Parse(link)+"\",\"visit_id\":\""+visit+"\"";
                const string route="/rest/v1/rpc/distance_mutual";
                while(visit==visitId&&!asleep&&active){
                    if(Now<nextBeat){yield return null;continue;}
                    if(bearer==""||Time.realtimeSinceStartup>=tokenUntil)yield break;
                    string payload=prefix+(queuedEcho==null?"":",\"reply\":\""+queuedEcho+"\"")+"}";
                    queuedEcho=null;
                    double start=Now;nextBeat=start+1.1;
                    using(var r=PostPair(sharedProject,route,payload,bearer)){
                        r.timeout=3;
                        yield return r.SendWebRequest();
                        if(visit!=visitId||asleep||!active)break;
                        if(r.result!=UnityWebRequest.Result.Success){
                            heardUntil=0;mutualRetry=Now+(r.responseCode==404?60:5);
                            if(r.responseCode==401){tokenUntil=0;nextSync=0;}
                            yield break;
                        }
                        var result=Decode<ListeningResult>(r.downloadHandler.text);
                        if(result!=null)Hear(result,start);
                    }
                }
                if(!asleep&&active&&bearer!=""){
                    using(var r=PostPair(sharedProject,route,prefix+",\"listening\":false}",bearer)){
                        r.timeout=2;yield return r.SendWebRequest();
                    }
                }
            }finally{mutualBusy=false;}
        }
    }
}
