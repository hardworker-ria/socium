using System;
using System.Collections.Generic;
using System.Numerics;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;

namespace Socium
{
    public sealed partial class Stage
    {
        readonly List<Part> district=new List<Part>();
        void StreetProps()
        {
            var random=new Random(791);
            float R() => (float)random.NextDouble();
            for(int i=-2;i<10;i++)
            {
                for(int j=-2;j<10;j++) Put("Field",8+i*16,0,8+j*16);
                Put("Asphalt",8+i*16,0,2.52f);
                if(i!=0 && i!=1) Put("Wire",10.5f+i*16,0,5.5f);
                Put("Mast",10.5f+i*16,0,5.5f);
                if(i!=1 && i!=2) Put("Ditch",6+i*16,0,5.89f);
                if(i>2 || i<0) Put("Ditch",13+i*16,0,5.89f);
                if(i%2==0) Put("Zebra",15.6f+i*16,0,2.52f);
            }
            Put("Wire",10.5f,0,16.5f);
            Put("Mast",10.5f,0,16.5f);
            Put("Mast",26.5f,0,16.5f);
            for(int i=0;i<5;i++) Put("Pavers",8+i*10,0,5.121f);
            Put("Pavers",10,0,15.14f,HalfPi);
            Put("Pavers",26,0,16.12f,HalfPi);
            Put("Pavers",15.5f,0,11.38f);
            int b=0;
            foreach(var site in District.Blocks) Put("Cottage"+b++%3,site.X+.5f,0,site.Z+2);
            foreach(var at in District.Trees)
            {
                var place=T(at.X+.5f,0,at.Z+.5f);
                Put(R()<.22f?"Fir":R()<.22f?"BareTree":"Birch"+random.Next(3),M.CreateScale(.61f+.49f*R())*Y(R()*6.2f)*place);
            }
            for(int i=0;i<160;i++)
            {
                float x=R()*68, z=R()*37+5.4f;
                if(z<16.2f && x>7.8f && x<26) continue;
                Put(i%2==0?"Weeds":"Bush",M.CreateScale(.62f+.44f*R())*Y(R()*6)*T(x,0,z));
            }
            for(int i=0;i<66;i++)
            {
                float x=R()*47,z=R()*15.76f;
                if(z>8 && (x>8 && x<15 || x>20 && x<26)) continue;
                Put("Leaves",Y(R()*6)*T(x,z<5?.026f:.043f,z));
            }
            for(int i=0;i<3;i++)
            {
                Put("Stack",38+i,0,17.64f);
                Put("Stack",10.6f+i,0,31.99f);
            }
            district.AddRange(Parts);
            Parts.Clear();
        }
        public static float BusPosition(WorldState w)
        {
            long t=w.Tick-w.District.Start-District.Departure;
            if(w.District.Service==Service.Running && t>1220) t=w.Tick-w.District.Start-57600;
            if(t < -125 || t>1220) return -50;
            if(w.District.Service==Service.Bypassed) return t<400?21.7f+t*.232f:-50;
            if(t<=0) return 21.7f+t*.232f;
            if(t<=27) return 21.7f+t*.232f*(1-t/54f);
            if(t<=677) return 24.832f;
            float a=t-677;
            return 24.832f+(a>54?(a-27)*.246f:a*a*.246f/108);
        }
        void Vehicle(float x,float z,bool bus)
        {
            Put(bus?"Bus27":"Lorry",x,.026f,z);
            for(int i=-1;i<=1;i+=2)
            {
                float axis=x+(bus?2.77f*i:i==1?1.83f:-1.91f);
                for(int side=-1;side<=1;side+=2)
                    Put("Wheel",Z(-x/.457f)*T(axis,.482f,z+side*(bus?1.12f:1.04f)));
                Shade(axis,z,1.52f,.73f);
            }
        }
        // The wind travels down the street. Each frame starts from the planted transform.
        static float Gust(float t,float x,float z)
        {
            float phase=t+.131f*x+.044f*z;
            return .48f+.31f*MathF.Sin(phase*.79f)+.21f*MathF.Sin(phase*1.83f+.8f);
        }

        static M WindPose(M m,string species,float t,bool rain)
        {
            float phase=1.37f*m.M41+2.21f*m.M43;
            float gust=Gust(t,m.M41,m.M43);
            float flutter=MathF.Sin(t*3.4f+phase)+.42f*MathF.Sin(t*5.7f-.61f*phase);
            float bend=species switch {
                "Weeds" or "Ditch"=>.32f, "Bush"=>.091f, "Fir"=>.024f, "BareTree"=>.019f, _=>.048f
            };
            bend*=m.M22*(rain?1f:.62f);
            // Wind displacement grows with height, leaving the roots in place.
            m.M21-=bend*(.05f+gust*gust+.17f*flutter);
            m.M23+=bend*(.21f*MathF.Sin(t*1.62f+phase)-.26f*gust);
            return m;
        }

        void ShedLeaves(M tree,float t)
        {
            float x=tree.M41,z=tree.M43;
            for(int i=0;i<4;i++)
            {
                float seed=.39f*x+.72f*z+2.39f*i;
                float cycle=t*(.203f+.038f*MathF.Sin(seed))+seed;
                float batch=MathF.Floor(cycle);
                float v=cycle-batch;
                float size=Ease(v*8)*Ease((1-v)*9);
                if(size<.04f) continue;
                float phase=seed+batch*2.4f;
                float flutter=v*19+phase;
                float drift=v*(3.25f+1.52f*Gust(t-v*4,x,z));
                float dx=.81f*MathF.Cos(phase)-drift+.31f*MathF.Sin(flutter);
                float dz=.71f*MathF.Sin(phase)+.31f*MathF.Cos(flutter)-v*(z<9?2.45f:.41f);
                float dy=.081f+tree.M22*(1-v)*(4.66f+.62f*MathF.Sin(phase)+.28f*MathF.Cos(flutter));
                Put("Falling",M.CreateScale(size)*Z(.93f*MathF.Sin(flutter))*X(phase+v*9)*Y(v*12)*T(x+dx,dy,z+dz));
            }
        }

        void Town(Game game)
        {
            if(district.Count==0) StreetProps();
            var w=game.State;
            var d=w.District;
            var c=game.Camera;
            float t=game.AnimationTime;
            bool rain=d.Rain(w.Tick);
            foreach(var prop in district)
            {
                var m=prop.Matrix;
                var pos=new V(m.M41,0,m.M43)-c.Center;
                if(MathF.Abs(V.Dot(pos,c.Right))>c.Height*1.6f+18 || MathF.Abs(V.Dot(pos,c.Far))>c.Height+17) continue;
                if(prop.Name=="Leaves" || prop.Name=="Weeds")
                {
                    if(c.Height>25 || MathF.Abs(V.Dot(pos,c.Up))>c.Height*.5f+3) continue;
                }
                switch(prop.Name)
                {
                    case "Birch0": case "Birch1": case "Birch2":
                        if(c.Height<=25 && MathF.Abs(V.Dot(pos,c.Right))<c.Height*1.3f+6 &&
                            MathF.Abs(V.Dot(pos,c.Up))<c.Height*.5f+6) ShedLeaves(m,t);
                        break;
                    case "BareTree": case "Fir": case "Bush": case "Weeds": case "Ditch":
                        break;
                    default:
                        Parts.Add(prop);
                        continue;
                }
                Put(prop.Name,WindPose(m,prop.Name,t,rain));
            }
            long ticks=w.Tick-d.Start;
            float bus=BusPosition(w);
            if(bus>-49) Vehicle(bus,3.554f,true);
            long truck=(ticks+94)%2040;
            if(truck<527) Vehicle(-6+truck*.246f,1.155f,false);
            var heater=d.HeaterAt;
            if(d.Mounted)
            {
                var place=heater==w.Bed?Y(w.BedDirection*HalfPi):M.Identity;
                Put("Radiator",Y(HalfPi)*T(.467f,.05f,0)*place*T(heater.X+.5f,0,heater.Z+.5f));
            }
            else Put("Radiator",8.22f,.054f,14.31f,HalfPi);
            Put("StationFloor",23,0,10);
            if(game.Roof) Put("StationRoof",23,0,10);
            for(int i=0;i<7;i++)
            {
                var cell=District.Seat(i);
                Put("StationSeat",cell.X+.5f,.024f,cell.Z+.5f,cell.Z==8?MathF.PI:0);
            }
            if(w.Shop.InHall)
            {
                Put("OrderTable",20.54f,.044f,11.44f);
                Put("Cup",20.42f,.789f,11.34f);
                Put("Cup",20.81f,.789f,11.49f);
            }
            if(d.Food.Booked) Put("Parcel",20.54f,w.Shop.InHall?.822f:.05f,11.44f);
            Put("StationClock",22.48f,1.858f,11.883f);
            Put("ClockHand",Z(-w.Tick*MathF.PI/1800)*T(22.48f,1.858f,11.774f));
            Put("ClockHand",M.CreateScale(1,.68f,1)*Z(-(w.Tick+28800)*MathF.PI/21600)*T(22.48f,1.858f,11.762f));
            Put("Poster",20.141f,1.471f,10.55f,-HalfPi);
            if(d.Printed>0) Put("Poster",23.5f,1.47f,11.87f);
            if(d.Printed>1) Put("Poster",20.5f,1.41f,11.87f);
            if(!d.Sealed) Put("PatchGlass",25.5f,0,11.85f);
            Put(d.Board?"Flag":"Plinth",22.44f,.039f,5.48f);
            if(d.Backup || d.LineFixed) Put("Parcel",26.93f,.049f,5.5f);
            if(d.Heater)
            {
                Put("Brazier",24.5f,0,11.49f);
                if(d.Fire(w.Tick))
                {
                    Put("Embers",24.5f,0,11.49f);
                    for(int i=0;i<6;i++)
                    {
                        float v=(t*.57f+i/6f)%1;
                        float drift=.62f+.85f*Gust(t-v*1.75f,24.5f,11.68f);
                        Put("Smoke",M.CreateScale(.35f+.82f*MathF.Sin(v*MathF.PI))*Y(t+v)*
                            T(24.5f-drift*v*v+.085f*MathF.Sin(v*8+t),3.29f+v*1.53f,11.68f-.24f*v));
                    }
                }
            }
        }
    }
}
