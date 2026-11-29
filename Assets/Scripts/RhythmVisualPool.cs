using System.Collections.Generic;
using UnityEngine;

namespace RhythmMilestone
{
    public sealed partial class RhythmGamePrototype
    {
        readonly Dictionary<(bool hold, bool label, bool chord, bool bridge), Stack<Note>> notePools =
            new Dictionary<(bool, bool, bool, bool), Stack<Note>>();
        readonly Stack<Effect> effectPool = new Stack<Effect>();
        readonly ParticleSystem[] hitSparks = new ParticleSystem[4];
        Material effectMaterial;

        void OnDestroy()
        {
            if (Application.isPlaying) Destroy(effectMaterial);
            else DestroyImmediate(effectMaterial);
        }

        Note AcquireNote(ChartNote data)
        {
            bool chord = data.chordPartner != null;
            var style = (hold: data.duration > 0, label: !data.bonus || data.question.Gesture == NoteGesture.Drag,
                chord, bridge: chord && data.lane < data.chordPartner.lane);
            if (!notePools.TryGetValue(style, out var pool))
            {
                pool = new Stack<Note>();
                notePools.Add(style, pool);
            }
            var note = pool.Count > 0 ? pool.Pop() : CreateNote(style.hold, style.label, style.chord, style.bridge, pool);
            note.data = data;
            note.started = false;
            note.transform.SetParent(tracks[data.lane],false);
            Color color = colors[data.lane];
            note.aura.color = Alpha(color,.4f);
            note.head.color = color;
            note.shine.color = Color.Lerp(color,Color.white,.8f);
            if (note.hold != null)
            {
                note.hold.Reset(data.End);
                note.tail.color = Alpha(color,.32f);
                note.tailCore.color = Alpha(color,.8f);
                note.cap.color = color;
            }
            if (note.answer != null)
                note.answer.text = data.bonus ? "◆" : data.question.Choices[data.lane].ToString();
            return note;
        }

        Note CreateNote(bool hold, bool label, bool chord, bool bridge, Stack<Note> pool)
        {
            var root = new GameObject("Rhythm note").transform;
            root.SetParent(line,false);
            root.gameObject.SetActive(false);
            var note = new Note(root,pool);
            if (hold)
            {
                note.hold = new HoldTracker(0);
                note.tail = Sprite("Sustain Ribbon",root,capsule,Color.white,7);
                note.tailCore = Sprite("Sustain Thread",root,white,Color.white,8);
                note.cap = Sprite("Release Cap",root,capsule,Color.white,10);
                note.cap.transform.localScale = new Vector3(.7f,.10f,1);
                note.markers = new SpriteRenderer[3];
                for (int i = 0; i < note.markers.Length; i++)
                {
                    var marker = Sprite("Sustain marker",root,white,Color.white,9);
                    marker.transform.localScale = new Vector3(.09f,.09f,1);
                    marker.transform.localRotation = Quaternion.Euler(0,0,45);
                    note.markers[i] = marker;
                }
                var diamond = Sprite("Hold Diamond",root,white,Color.white,14).transform;
                diamond.localPosition = new Vector3(.43f,0,0);
                diamond.localRotation = Quaternion.Euler(0,0,45);
                diamond.localScale = new Vector3(.07f,.07f,1);
            }
            note.aura = Sprite("Soft Glow",root,glow,Color.white,9);
            note.aura.transform.localScale = new Vector3(1.45f,.6f,1);
            note.head = Sprite("Note Frame",root,capsule,Color.white,11);
            note.head.transform.localScale = new Vector3(1.10f,.42f,1);
            var inset = Sprite("Note Face",root,capsule,new Color(.065f,.09f,.18f),12);
            inset.transform.localScale = new Vector3(.96f,.30f,1);
            note.shine = Sprite("Note Highlight",root,capsule,Color.white,13);
            note.shine.transform.localPosition = new Vector3(0,.15f,0);
            note.shine.transform.localScale = new Vector3(.82f,.035f,1);
            if (chord) BuildChordGuide(note,bridge);
            if (label)
            {
                var answer = new GameObject("Note label").AddComponent<TextMesh>();
                answer.transform.SetParent(root,false);
                answer.transform.localPosition = new Vector3(0,0,-.01f);
                answer.anchor = TextAnchor.MiddleCenter;
                answer.alignment = TextAlignment.Center;
                answer.fontSize = 64;
                answer.characterSize = .065f;
                answer.color = Color.white;
                answer.GetComponent<MeshRenderer>().sortingOrder = 16;
                note.answer = answer;
            }
            return note;
        }

        void UpdateHoldRibbon(Note note, float time, float speed)
        {
            Color lane = colors[note.data.lane];
            float remaining = note.started ? Mathf.Max(0,note.data.End-time) : note.data.duration;
            float length = remaining * speed;
            float progress = Mathf.Clamp01(1 - remaining / note.data.duration);
            float beat = Mathf.Repeat((time-BeatOffset)*Bpm/60,1);
            float pulse = note.started && !reducedMotion ? (1-beat)*(1-beat) : 0;
            note.tail.transform.localPosition = note.tailCore.transform.localPosition = Vector3.up*(length*.5f);
            note.tail.transform.localScale = new Vector3(note.started ? .46f : .34f,length,1);
            note.tailCore.transform.localScale = new Vector3(note.started ? .07f+pulse*.07f : .04f,length,1);
            note.cap.transform.localPosition = Vector3.up*length;
            note.cap.transform.localScale = new Vector3(.70f+.30f*progress,.10f+.055f*progress,1);
            note.cap.color = Color.Lerp(lane,Color.white,progress);
            note.aura.color = Alpha(lane,note.started ? .66f+pulse*.24f : .4f);
            note.aura.transform.localScale = new Vector3(1.45f+.48f*pulse,.6f+.22f*pulse,1);
            // Each marker passes the receptor once, at a quarter of the hold.
            for (int i = 0; i < note.markers.Length; i++)
            {
                float fromCap = note.data.duration * (3-i) / 4f;
                float y = (remaining-fromCap)*speed;
                var marker = note.markers[i];
                marker.enabled = y > .19f && length-y > .10f;
                marker.transform.localPosition = Vector3.up*y;
                marker.color = Color.Lerp(lane,Color.white,note.started ? .9f : .45f);
            }
        }

        static void RecycleNote(Note note)
        {
            note.obj.SetActive(false);
            note.data = null;
            note.pool.Push(note);
        }

        void BuildHitSparks(int lane)
        {
            var root = new GameObject("Hit sparks");
            root.transform.SetParent(tracks[lane],false);
            var system = root.AddComponent<ParticleSystem>();
            system.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSize3D = true;
            main.maxParticles = 128;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,.4f));
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(1,0), new GradientAlphaKey(.25f,.5f), new GradientAlphaKey(0,1) });
            color.color = new ParticleSystem.MinMaxGradient(fade);

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = effectMaterial;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.sortingOrder = 19;
            hitSparks[lane] = system;
        }

        void EmitSparks(int lane, int count, float strength, Color color)
        {
            var system = hitSparks[lane];
            if (!system.isPlaying) system.Play();
            var spark = new ParticleSystem.EmitParams {
                position = new Vector3(0,.06f,0),
                startColor = Color.Lerp(color,Color.white,.35f),
                startSize3D = new Vector3(.035f,.12f,1)
            };
            for(int i=0;i<count;i++)
            {
                spark.rotation = Random.Range(0,180);
                spark.velocity = new Vector3(Random.Range(-2.8f,2.8f),Random.Range(.8f,4f),0)*strength;
                spark.startLifetime = Random.Range(.2f,.5f);
                system.Emit(spark,1);
            }
        }

        void AddEffect(int lane, Sprite texture, Color color, int order, Vector3 scale, float life)
        {
            Effect effect;
            if (effectPool.Count == 0)
                effect = new Effect(Sprite("Hit effect",tracks[lane],texture,color,order));
            else
                effect = effectPool.Pop();

            var sprite = effect.sprite;
            sprite.sprite = texture;
            sprite.sortingOrder = order;
            sprite.color = color;
            effect.transform.SetParent(tracks[lane],false);
            effect.transform.localPosition = Vector3.zero;
            effect.transform.localScale = scale;
            effect.color = color;
            effect.scale = scale;
            effect.life = life;
            effect.age = 0;
            sprite.gameObject.SetActive(true);
            effects.Add(effect);
        }

        void RecycleEffect(Effect effect)
        {
            effect.sprite.gameObject.SetActive(false);
            effectPool.Push(effect);
        }

        sealed class Note
        {
            public readonly GameObject obj;
            public readonly Transform transform;
            public readonly Stack<Note> pool;
            public ChartNote data;
            public HoldTracker hold;
            public TextMesh answer;
            public SpriteRenderer aura, head, shine, tail, tailCore, cap, chordLink;
            public bool started;
            public SpriteRenderer[] markers;

            public Note(Transform root, Stack<Note> pool)
            {
                transform = root;
                obj = root.gameObject;
                this.pool = pool;
            }
        }

        sealed class Effect
        {
            public readonly SpriteRenderer sprite;
            public readonly Transform transform;
            public Vector3 scale;
            public Color color;
            public float life, age;

            public Effect(SpriteRenderer sprite)
            {
                this.sprite = sprite;
                transform = sprite.transform;
            }
        }
    }
}
