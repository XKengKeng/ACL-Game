using System;
using System.Collections.Generic;
using UnityEngine;

namespace RhythmMilestone
{
    // Original PCM percussion, played on the DSP clock instead of accumulated frame deltas.
    public sealed class PulseAudio : MonoBehaviour
    {
        const int Rate=44100;
        AudioSource effects, music;
        AudioClip backing,calibrationClip;
        float preparedBpm,preparedDuration; bool preparedAdvanced;
        float[] cueTimes=new float[0];
        AudioClip click,correct,drag,wrong,hold,kick,snare,hat;
        AudioClip[] plucks;
        double origin;
        bool running,muted;
        public bool Muted => muted;

        void Awake()
        {
            effects=gameObject.AddComponent<AudioSource>(); effects.playOnAwake=false;
            music=gameObject.AddComponent<AudioSource>(); music.playOnAwake=false; music.spatialBlend=0;
            click=Crystal("Crystal tick",.055f,1567.98,.19,.012,0);
            correct=HitSound(NoteGesture.Tap);
            drag=HitSound(NoteGesture.Drag);
            hold=HitSound(NoteGesture.Hold);
            wrong=Tone("Muted miss",.075f,185,105,.13f);
            kick=Drum("Kick",.24f,0); snare=Drum("Snare",.13f,1); hat=Drum("Hi hat",.045f,2);
            float[] notes={130.81f,155.56f,196f,233.08f}; plucks=new AudioClip[4];
            for(int i=0;i<4;i++) plucks[i]=Tone("Orbit pluck "+i,.24f,notes[i],notes[i],.22f);
        }
        public void Prepare(float bpm,float duration,bool advanced,float[] targets)
        {
            bool same=backing!=null && preparedBpm==bpm && preparedDuration==duration && preparedAdvanced==advanced && cueTimes.Length==targets.Length;
            if(same) for(int i=0;i<targets.Length;i++) if(cueTimes[i]!=targets[i]) { same=false; break; }
            if(same) return;
            Stop();
            if(backing!=null) { if(Application.isPlaying) Destroy(backing); else DestroyImmediate(backing); }
            cueTimes=(float[])targets.Clone(); preparedBpm=bpm; preparedDuration=duration; preparedAdvanced=advanced;
            var tones=new float[plucks.Length][];
            for(int i=0;i<tones.Length;i++) tones[i]=BeatTrack.Read(plucks[i]);
            backing=Clip("Sample aligned backing",BeatTrack.Render(bpm,duration,advanced,BeatTrack.Read(kick),BeatTrack.Read(snare),BeatTrack.Read(hat),tones,BeatTrack.Read(click),cueTimes));
        }
        public void Begin(double dspOrigin,float bpm,AudioClip song=null)
        {
            Stop();
            if(song==null && backing==null) Prepare(bpm,60,false,new float[0]);
            origin=dspOrigin;
            running=true; music.clip=song!=null?song:backing; music.loop=false; music.mute=muted;
            music.PlayScheduled(origin);
        }
        public double BeginCalibration()
        {
            Stop();
            if(calibrationClip==null)
            {
                var samples=new float[BeatTrack.SampleIndex(2.4)]; var tick=BeatTrack.Read(click);
                for(int i=0;i<4;i++) BeatTrack.Mix(samples,tick,i*.6,i==0?1:.65f);
                calibrationClip=Clip("Sync calibration / 100 BPM",samples);
            }
            music.clip=calibrationClip; music.loop=true; music.mute=false;
            double start=AudioSettings.dspTime+.6; music.PlayScheduled(start); return start;
        }
        public void Stop()
        { running=false; if(music!=null) music.Stop(); if(effects!=null) effects.Stop(); }
        public void ToggleMute()
        {
            muted=!muted; effects.mute=muted; music.mute=muted;
        }
        public void Click() { Play(click); }
        public void Hit(NoteGesture gesture, bool released, int points)
        {
            var clip = released ? hold : gesture == NoteGesture.Drag ? drag : correct;
            Play(clip, points >= 1000 ? 1f : points >= 650 ? .85f : .65f);
        }
        public void Wrong() { Play(wrong); }
        void Play(AudioClip clip, float gain = 1f) { if(Application.isPlaying && !muted) effects.PlayOneShot(clip, gain); }

        static AudioClip HitSound(NoteGesture gesture)
        {
            if (gesture==NoteGesture.Hold) return Crystal("Crystal release",.145f,1396.91,.30,.034,.13);
            if (gesture==NoteGesture.Drag) return Crystal("Crystal glide",.095f,1318.51,.24,.023,.025);
            return Crystal("Crystal tap",.085f,1174.66,.32,.018,0);
        }

        static AudioClip Crystal(string name,float seconds,double pitch,double volume,double decay,double shimmer)
        {
            var samples = new float[BeatTrack.SampleIndex(seconds)];
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / Rate;
                double phase = 2 * Math.PI * pitch * t;
                double attack = 1 - Math.Exp(-t / .00045);
                // Inharmonic partials decay at different rates, like struck glass.
                double sample = .58*Math.Sin(phase)*Math.Exp(-t/decay)
                    + .23*Math.Sin(phase*2.08)*Math.Exp(-t/(decay*.67))
                    + .13*Math.Sin(phase*2.91)*Math.Exp(-t/(decay*.4))
                    + .06*Math.Sin(phase*4.19)*Math.Exp(-t/.004);
                double tail = Math.Max(0,t-.013);
                sample += shimmer*Math.Sin(2*Math.PI*pitch*1.5*tail)
                    *(1-Math.Exp(-tail/.003))*Math.Exp(-tail/.029);
                double fade = Math.Min(1, (samples.Length - 1 - i) / (Rate * .004));
                samples[i] = (float)(volume * sample * attack * fade);
            }
            return Clip(name,samples);
        }
        static AudioClip Tone(string name,float seconds,float from,float to,float volume)
        {
            var samples=new float[(int)(seconds*Rate)]; double phase=0;
            for(int i=0;i<samples.Length;i++)
            {
                float p=(float)i/samples.Length; phase+=2*Math.PI*Mathf.Lerp(from,to,p)/Rate;
                float envelope=Mathf.Min(1,i/(Rate*.003f))*Mathf.Pow(1-p,2);
                samples[i]=(float)Math.Sin(phase)*envelope*volume;
            }
            return Clip(name,samples);
        }
        static AudioClip Drum(string name,float seconds,int type)
        {
            var samples=new float[(int)(seconds*Rate)]; var random=new System.Random(96+type); double phase=0;
            float previous=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/Rate,p=(float)i/samples.Length,noise=(float)random.NextDouble()*2-1;
                phase+=2*Math.PI*(type==0?45+105*Math.Exp(-t*40):185)/Rate;
                float value=type==0?(float)Math.Sin(phase):type==1?noise*.75f+(float)Math.Sin(phase)*.25f:(noise-previous)*.5f;
                previous=noise;
                samples[i]=value*Mathf.Exp(-p*(type==0?6:8))*Mathf.Min(1,i/50f)*.75f;
            }
            return Clip(name,samples);
        }
        static AudioClip Clip(string name,float[] samples)
        { var clip=AudioClip.Create(name,samples.Length,1,Rate,false); clip.SetData(samples,0); return clip; }
    }
}
