using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed partial class Game
    {
        public event Action<string,float> Sound;
        public float UiVolume=.65f, WorldVolume=.65f;
        readonly Dictionary<int,Cell> positions=new Dictionary<int,Cell>();
        readonly Dictionary<int,long> nextHammer=new Dictionary<int,long>();
        int lastCut;
        long nextStroke;
        bool pull;
        long heardTick=-1;
        WorldState soundWorld;
        bool audioPanel;
        public float RainLevel=>State.District?.Rain(State.Tick)==true && Speed>0?WorldVolume*.71f:0;

        // Only crossings happening after this client has seen the world can make noise.
        void Listen()
        {
            var w=State;
            bool silence=w!=soundWorld || w.Tick<heardTick || w.Tick-heardTick>20;
            if (silence)
            {
                positions.Clear();
                nextHammer.Clear();
                nextStroke=w.Tick;
                pull=false;
            }
            if (!silence && w.Tick==heardTick) return;
            if(!silence && w.District!=null)
            {
                long braking=w.District.Start+District.Departure-60;
                if(heardTick<braking && w.Tick>=braking && w.District.Board && w.District.Lit && w.District.CountReady()>=4)
                    Sound?.Invoke("Arrival",WorldVolume*.86f);
            }
            int cut=w.Shop?.Progress??0;
            if(!silence && cut>lastCut && w.Tick>=nextStroke)
            {
                // Workshop progress only advances while the saw is running.
                Sound?.Invoke(pull?"SawReturn":"SawStroke",WorldVolume*.68f);
                pull=!pull;
                nextStroke=w.Tick+21*Math.Max(1,Speed);
            }
            lastCut=cut;
            foreach(var p in w.People)
            {
                var distance=Math.Abs(Camera.Center.X-p.X)+Math.Abs(Camera.Center.Z-p.Z);
                if(!silence && (w.District==null || distance<14) && positions.TryGetValue(p.Id,out var old))
                {
                    if(old!=p.At)
                    {
                        if(Edge.Between(old,p.At).Equals(Rules.Door) || w.Doors.Contains(Edge.Between(old,p.At))) Sound?.Invoke("Latch",WorldVolume*.62f);
                        else Sound?.Invoke(p.At.X>=8 && p.At.X<15 && p.At.Z>=11 && p.At.Z<16 ? "FloorStep" : "PathStep",WorldVolume*.53f);
                    }
                    var a=p.Doing;
                    if((a?.Kind==Order.Work || a?.BedWork==true && a.Stage==1 || a?.Kind==Order.Production && w.Shop?.Scrapping==true || a?.Kind==Order.TownWork && a.Stage==1 && a.Repair!=Repair.Tea && a.Repair!=Repair.Kitchen) && a.Phase==Phase.Using &&
                        (!nextHammer.TryGetValue(p.Id,out var next) || w.Tick>=next))
                    {
                        Sound?.Invoke("Hammer",WorldVolume*.54f);
                        nextHammer[p.Id]=w.Tick+11*Math.Max(1,Speed);
                    }
                    if(a?.Kind==Order.Eat && a.Phase==Phase.Using && a.Elapsed>=34 && a.Elapsed-(w.Tick-heardTick)<34)
                        Sound?.Invoke("Bite",WorldVolume*.7f);
                }
                positions[p.Id]=p.At;
            }
            soundWorld=w;
            heardTick=w.Tick;
        }
        void SoundPanel()
        {
            float x=width-228,y=height-204;
            Panel(x,y,205,109);
            float Next(float v) => v<.4f?.65f:v<.9f?1:0;
            if(Button("Меню  "+(int)(UiVolume*100)+"%",x+12,y+11,180,39)) UiVolume=Next(UiVolume);
            if(Button("Двор  "+(int)(WorldVolume*100)+"%",x+12,y+59,180,39)) WorldVolume=Next(WorldVolume);
        }
    }
}
