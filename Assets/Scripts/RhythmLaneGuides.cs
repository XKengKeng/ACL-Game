using UnityEngine;

namespace RhythmMilestone
{
    public sealed partial class RhythmGamePrototype
    {
        const float LaneLength = 8f;
        // Covers eight units at the slowest speed (0.5x Orbital) at 144 BPM.
        const int BeatGuideCount = 16;
        readonly SpriteRenderer[,] beatGuides = new SpriteRenderer[BeatGuideCount,4];
        readonly Transform[] beatGuideTracks = new Transform[4];
        float guideSpacing;
        int guideBeat = int.MinValue, visibleGuideRows = -1;
        static readonly Color ChordGold = new Color(1f,.86f,.46f);
        static readonly Color DownbeatColor = new Color(.75f,.86f,1f,.65f);
        static readonly Color BeatColor = new Color(.62f,.76f,.9f,.43f);

        void BuildLaneGuides(int lane, Transform track)
        {
            var surface=Sprite("Lane surface",track,white,Color.Lerp(new Color(.065f,.09f,.15f),colors[lane],.12f),-13);
            surface.transform.localPosition=Vector3.up*(LaneLength*.5f);
            surface.transform.localScale=new Vector3(1.52f,LaneLength,1);
            for(int side=-1;side<=1;side+=2)
            {
                var rail=Sprite("Lane edge",track,white,Alpha(colors[lane],.60f),-10);
                rail.transform.localPosition=new Vector3(side*.756f,LaneLength*.5f,0);
                rail.transform.localScale=new Vector3(.018f,LaneLength,1);
            }
            var guides = new GameObject("Scrolling beat guides").transform;
            guides.SetParent(track,false);
            beatGuideTracks[lane] = guides;
            for(int row=0;row<BeatGuideCount;row++)
                beatGuides[row,lane]=Sprite("Beat line",guides,white,BeatColor,-9);
        }

        void UpdateBeatGuides(float t)
        {
            float beatLength=60f/Bpm;
            int firstBeat=Mathf.CeilToInt((t-BeatOffset)/beatLength);
            float speed=TravelSpeed;
            float firstY=(BeatOffset+firstBeat*beatLength-t)*speed;
            float spacing=beatLength*speed;
            int visible=Mathf.Clamp(1+Mathf.FloorToInt((LaneLength-firstY)/spacing),0,BeatGuideCount);
            for(int lane=0;lane<4;lane++)
                beatGuideTracks[lane].localPosition=Vector3.up*firstY;

            // The rows move as a group. Rebuild their layout only at beat
            // boundaries or when speed and visible row count change.
            bool restyle=(firstBeat&3)!=guideBeat;
            bool reposition=spacing!=guideSpacing;
            bool changeVisibility=visible!=visibleGuideRows;
            if(!restyle && !reposition && !changeVisibility) return;
            for(int row=0;row<BeatGuideCount;row++)
            {
                bool downbeat=((firstBeat+row)&3)==0;
                for(int lane=0;lane<4;lane++)
                {
                    var guide=beatGuides[row,lane];
                    if(changeVisibility) guide.enabled=row<visible;
                    if(reposition) guide.transform.localPosition=Vector3.up*(row*spacing);
                    if(restyle)
                    {
                        guide.transform.localScale=new Vector3(1.5f,downbeat?.036f:.018f,1);
                        guide.color=downbeat?DownbeatColor:BeatColor;
                    }
                }
            }
            guideBeat=firstBeat&3;
            guideSpacing=spacing;
            visibleGuideRows=visible;
        }

        void BuildChordGuide(Note note,bool bridge)
        {
            var root=note.transform;
            for(int i=0;i<2;i++)
            {
                var mark=Sprite("Chord mark",root,white,ChordGold,15);
                mark.transform.localPosition=new Vector3((i-.5f)*.16f,0,0);
                mark.transform.localScale=new Vector3(.075f,.20f,1);
            }
            if (bridge)
                note.chordLink=Sprite("Chord link",root,white,Alpha(ChordGold,.87f),6);
        }

        void UpdateChordLink(Note note, float y)
        {
            var partner=note.data.chordPartner;
            var link=note.chordLink;
            link.enabled=!note.started && !partner.question.Resolved;
            if (!link.enabled) return;
            // Lane halves can face different directions in Orbital. Transform the
            // partner's head into this head's space before joining the two.
            var other=tracks[partner.lane].TransformPoint(new Vector3(0,y,0));
            var offset=note.transform.InverseTransformPoint(other);
            link.transform.localPosition=offset*.5f;
            link.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(offset.y,offset.x)*Mathf.Rad2Deg);
            link.transform.localScale=new Vector3(offset.magnitude,.038f,1);
        }
    }
}
