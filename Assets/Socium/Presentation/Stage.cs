using System;
using System.Collections.Generic;
using System.Numerics;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;

namespace Socium
{
    public sealed partial class Stage
    {
        public readonly List<Part> Parts = new List<Part>(420);
        public readonly List<Vector4> Shadows = new List<Vector4>();
        readonly List<Part> garden = new List<Part>();
        readonly Dictionary<int,Pose> poses = new Dictionary<int,Pose>();
        const float HalfPi = MathF.PI/2;
        float door;
        class Pose
        {
            public float Angle = MathF.PI, X, Z, Cycle, Walking, Lying, Emotion, Seated, AtRest;
            public bool Fresh = true;
            public BedPlace Bed;
        }

        static M T(float x,float y,float z) => M.CreateTranslation(x,y,z);
        static M X(float angle) => M.CreateRotationX(angle);
        static M Y(float angle) => M.CreateRotationY(angle);
        static M Z(float angle) => M.CreateRotationZ(angle);
        void Put(string name,M m) => Parts.Add(new Part(name,m));
        void Put(string name,float x,float y,float z,float yaw=0) => Put(name,Y(yaw)*T(x,y,z));
        void Shade(float x,float z,float radius,float strength=.35f) => Shadows.Add(new Vector4(x,z,radius,strength));
        public Stage()
        {
            Put("Ground",0,0,0);
            Put("Floor",11.5f,0,13.5f);
            Put("Rug",11.71f,0,13.1f);
            Put("Fridge",8.5f,.04f,15.5f);
            Put("Lamp",14.5f,.04f,15.5f);
            Put("Table",10.5f,.04f,13.5f);
            Put("Plate",10.5f,.838f,13.31f);
            Put("Chair",9.5f,.04f,13.5f,-HalfPi);
            Put("Bench",17,.01f,8.5f,.05f);
            Put("Post",15.5f,.01f,4.85f);
            Put("Stack",12.5f,0,7.5f);
            for (int i=0; i<12; ++i)
            {
                Put("Fence",1+2*i,0,23.91f);
                Put("Fence",.11f,0,1+2*i,HalfPi);
                Put("Fence",23.89f,0,1+2*i,-HalfPi);
                if (i!=5 && i!=6) Put("Fence",1+2*i,0,.11f);
            }
            foreach (var t in new[] { (5.5f,12.5f,1f),(17.5f,12.5f,1.14f),(6.5f,16.5f,1.1f),(19.5f,16.5f,.88f),(7.5f,7.5f,.74f) })
                Put("Tree",M.CreateScale(t.Item3)*Y(t.Item1)*T(t.Item1,0,t.Item2));
            var random = new Random(139);
            float R() => (float)random.NextDouble();
            for (int i=0;i<34;i++)
            {
                float x=.8f+R()*22.4f;
                Put("Bush", M.CreateScale(.81f+.54f*R())*T(x,0,18+R()*4.7f));
            }
            foreach (var t in new[] { (7.4f,11.4f),(6.8f,11.2f),(15.6f,11.56f),(16.12f,11.74f),(17.95f,9f),(6.8f,7.56f),(8.2f,7.29f),(18.13f,12.04f) })
                Put("Bush",M.CreateScale(.75f+.33f*R())*Y(R()*3)*T(t.Item1,0,t.Item2));
            for (int i=0; i<128; ++i)
            {
                float x=2+R()*20, z=2+R()*16;
                if (x>7.5f && x<15.5f && z>10.51f && z<16.45f || x>10.16f && x<12.86f && z<11 || z>4.5f && z<6.45f && x>=12 && x<16) continue;
                Put("Patch",M.CreateScale(.73f+.58f*R())*Y(R()*5)*T(x,0,z));
            }
            for (int j=0;j<10;j++)
                foreach (float x in new[] { 10.1f, 12.9f }) Put("Patch",M.CreateScale(.76f)*T(x,0,j+.4f));
            for(int i=0;i<44;i++)
            {
                float x=R()*23f+.5f;
                Put(i%5==1?"BareTree":"Fir",M.CreateScale(.74f+.54f*R())*Y(R()*5)*T(x,0,18.3f+R()*5));
            }
            for(int i=0;i<72;i++)
            {
                float x=.8f+22.4f*R();
                Put("Weeds",M.CreateScale(.8f+R()*.4f)*T(x,0,16.3f+R()*1.89f));
            }
            foreach(var c in new[]{ (5.5f,9f),(6.1f,8.5f),(16f,10f),(8f,9f),(15.5f,14f),(6.4f,11.3f),(7.5f,16.5f),(15.4f,11.2f) })
                for(int i=0;i<5;++i) Put("Weeds",Y(R()*4)*T(c.Item1+R()-.5f,0,c.Item2+R()-.5f));
            garden.AddRange(Parts);
            Parts.Clear();
        }

        public void Build(Game game, float dt)
        {
            var w = game.State;
            var eye = game.Camera.Eye-game.Camera.Center;
            Parts.Clear();
            Shadows.Clear();
            bool town=w.District!=null;
            if(town) Town(game);
            foreach (var part in garden)
            {
                var m = part.Matrix;
                if(town && (part.Name=="Ground" || part.Name=="Post" || part.Name=="Fence" || part.Name=="Bush" ||
                    part.Name=="Patch" || part.Name=="Fir" || part.Name=="BareTree" || part.Name=="Weeds" && m.M43>16)) continue;
                if (part.Name=="Tree")
                {
                    float scale=m.M22;
                    float visibility=1;
                    var crown=new V(m.M41,2.88f*scale,m.M43);
                    foreach(var person in w.People)
                    {
                        var relative=crown-new V(person.X,1.12f,person.Z);
                        if(V.Dot(relative,eye)<=0) continue;
                        float dx=V.Dot(relative,game.Camera.Right);
                        float dy=V.Dot(relative,game.Camera.Up);
                        float distance=MathF.Sqrt(dx*dx+dy*dy);
                        visibility=Math.Min(visibility,Ease((distance-1.6f*scale)/1.21f));
                    }
                    // Shorten foliage along a blocked sight line. The trunk cell remains occupied.
                    if (visibility<1) m=M.CreateScale(town?.54f+.46f*visibility:1,.16f+.84f*visibility,town?.54f+.46f*visibility:1)*m;
                }
                if(part.Name=="Stack") { if(w.Planks==0) continue; m=M.CreateScale(1,Math.Min(1,w.Planks/8f),1)*m; }
                if(town && (part.Name=="Tree" || part.Name=="Weeds")) m=WindPose(m,part.Name,game.AnimationTime,w.District.Rain(w.Tick));
                Put(town && part.Name=="Tree"?"Birch"+((int)m.M41%3):part.Name,m);
                if (part.Name == "Tree" || part.Name == "Bush") Shade(m.M41,m.M43,part.Name == "Tree"? 1.65f : .91f);
                else if (part.Name == "Table" || part.Name == "Bench" || part.Name == "Fridge" || part.Name == "Chair")
                    Shade(m.M41,m.M43,.86f);
            }
            foreach(var cell in w.Cover)
            {
                if(town && District.InHall(cell)) continue;
                Put("Deck",cell.X+.5f,.014f,cell.Z+.5f);
                if(game.Roof) Put("Sheet",cell.X+.5f,2.489f,cell.Z+.5f);
            }
            if(game.Tool==Order.Cover) foreach(var cell in game.RoofPreview)
                Put(game.PreviewError==null?"QuietTile":"LoudTile",cell.X+.5f,.064f,cell.Z+.5f);
            foreach (var e in w.Walls)
            {
                int x=e.At.X, z=e.At.Z;
                bool side = e.Vertical;
                bool house = side ? (x==8 || x==15) && z>=11 && z<16 : (z==11 || z==16) && x>=8 && x<15;
                bool cut = house && !game.Roof && (side ? (x==15 ? eye.X>0 : eye.X<0) : (z==11 ? eye.Z<0 : eye.Z>0));
                if(!house && !game.Roof)
                {
                    var behind=side?(eye.X>0?e.Other:e.At):(eye.Z>0?e.Other:e.At);
                    if(game.ViewMap.RoomArea(behind)>0) cut=true;
                }
                bool window = house && (side ? z==13 : x==9 || x==13);
                float wx = x+(side?0:.5f), wz = z+(side?.5f:0);
                if(town && (District.InHall(e.At)||District.InHall(e.Other)))
                {
                    bool glass=!side && (x==21 || x==25) || side && z==9;
                    Put(cut?"StationCut":glass?"StationGlass":"StationWall",wx,0,wz,side?HalfPi:0);
                }
                else Put(cut?"Low":window?"Window":"Wall",wx,0,wz,side?HalfPi:0);
                if(town && house && !cut && w.District.Insulated) Put("Cladding",wx,0,wz,side?HalfPi:0);
                if(!cut && house && !side && z==16 && x==11) Put("Picture",wx,1.51f,15.866f);
                if(!cut && house && side && x==8 && z==12)
                {
                    bool aboveBed=w.MainBed.Contains(e.At);
                    foreach(var place in w.ExtraBeds) aboveBed|=place.Contains(e.At);
                    if(!aboveBed) Put("Shelf",8.231f,1.42f,12.154f,HalfPi);
                }
                if(!cut && window && !side && z==11) Put("FlowerBox",wx,.638f,10.742f);
                Shade(wx,wz,.89f,.21f);
            }
            bool near = false, picked = false, insideDoor = false;
            foreach (var p in w.People)
            {
                if (eye.Z<0 && !game.Roof && p.Z>11.87f && p.Z<14 && MathF.Abs(p.X-11.5f+(p.Z-11)*eye.X/-eye.Z)<1.07f)
                    insideDoor=true;
                if (Math.Abs(p.X-11.5f)<.86f && Math.Abs(p.Z-11)<1.17f) near=true;
                if (p.Doing?.Kind==Order.Eat && p.Doing.Phase==Phase.Using && p.Doing.Elapsed>=18) picked=true;
            }
            door += ((near && !w.DoorBlocked ? 1 : 0)-door)*Math.Min(1,dt*11);
            if (w.DoorBlocked) Put("Wall",11.5f,0,11);
            else if (!insideDoor || near)
            {
                Put("DoorFrame",11.5f,0,11);
                Put("Door",11.082f,.025f,11,-door*1.65f);
            }
            foreach(var e in w.Doors)
            {
                if(town && !game.Roof && e.At.Z==8 && e.At.X==22 && eye.Z<0) continue;
                bool swing=false;
                foreach(var who in w.People)
                    if(who.Stride!=0 && Edge.Between(who.At,who.Next).Equals(e)) swing=true;
                var frame=Y(e.Vertical?HalfPi:0)*T(e.At.X+(e.Vertical?0:.5f),0,e.At.Z+(e.Vertical?.5f:0));
                Put("DoorFrame",frame);
                Put("Door",Y(swing?-1.57f:0)*T(-.418f,.025f,0)*frame);
            }
            if(w.Shop!=null)
            {
                Put("Joinery",9.5f,.04f,15.5f);
                Shade(9.5f,15.5f,.85f,.61f);
                var s=w.Shop;
                if(s.Dropped) Put(s.Step==JobStep.PickUp?"Parcel":"OrderTable",s.Cargo.X+.5f,.052f,s.Cargo.Z+.5f);
                else if(s.Step==JobStep.Saw) Put("Parcel",9.55f,.924f,15.26f);
                else if((s.Step==JobStep.Load && !s.Resale) || s.Scrapping) Put("OrderTable",9.55f,.925f,15.38f);
                if(game.MarkRooms)
                {
                    var map=game.ViewMap;
                    for(int i=8;i<15;i++) for(int j=11;j<16;j++)
                    {
                        var cell=new Cell(i,j);
                        Put(map.SameRoom(cell,Workshop.Bench) || map.OpenPortal(cell,Workshop.Bench)?"LoudTile":"QuietTile",i+.5f,.086f,j+.5f);
                    }
                }
            }
            if (game.Roof) Put("Roof",11.5f,0,13.5f);
            if (w.Stock>0 && !picked) Put(w.District?.Food.OnPlate==true?"Pie":"Apple",10.5f,.868f,13.31f);
            void Mattress(BedPlace bed)
            {
                var a=bed.Foot;
                var b=bed.Head;
                if(bed.Building)
                {
                    Put("QuietTile",a.X+.5f,.078f,a.Z+.5f);
                    Put("QuietTile",b.X+.5f,.078f,b.Z+.5f);
                    var work=w.AtBed(bed.Key)?.Doing;
                    if(work?.Phase==Phase.Using && work.Stage==1)
                        Put("Parcel",(a.X+b.X+1)*.5f,.097f,(a.Z+b.Z+1)*.5f,bed.Direction*HalfPi);
                    return;
                }
                Put("Bed",(a.X+b.X+1)*.5f,.04f,(a.Z+b.Z+1)*.5f,bed.Direction*HalfPi);
                Shade(a.X+.5f,a.Z+.5f,.87f);
                Shade(b.X+.5f,b.Z+.5f,.87f);
            }
            Mattress(w.MainBed);
            foreach(var bed in w.ExtraBeds) Mattress(bed);
            foreach (var p in w.People)
            {
                if(p.Away) continue;
                Actor(p,game,dt);
                if (p.Doing?.Project!=true) continue;
                if(p.Doing.Covering)
                {
                    foreach(var cell in p.Doing.Tiles) Put("QuietTile",cell.X+.5f,.067f,cell.Z+.5f);
                    continue;
                }
                foreach(var e in p.Doing.Remaining)
                    Put("Ghost",e.At.X+(e.Vertical?0:.5f),.044f,e.At.Z+(e.Vertical?.5f:0),e.Vertical?HalfPi:0);
                var site=p.Doing.Site;
                Put("Ghost",site.At.X+(site.Vertical?0:.5f),.044f,site.At.Z+(site.Vertical?.5f:0),site.Vertical?HalfPi:0);
            }
            if(game.Shaping) foreach(var e in game.Preview)
                Put(game.PreviewError==null?"Ghost":"Blocked",e.At.X+(e.Vertical?0:.5f),.044f,e.At.Z+(e.Vertical?.5f:0),e.Vertical?HalfPi:0);
            if (game.Tool == Order.Build || game.Tool == Order.Remove)
            {
                var e = game.HoverEdge;
                Put(game.PreviewError==null?"Ghost":"Blocked",e.At.X+(e.Vertical?0:.5f),.044f,e.At.Z+(e.Vertical?.5f:0),e.Vertical?HalfPi:0);
            }
            if (game.BedTool)
            {
                var foot=game.Hover;
                var head=Rules.Step(foot,game.BedRotation);
                var side=Rules.Step(foot,game.BedRotation+3);
                string mark=game.PreviewError==null?"QuietTile":"LoudTile";
                Put(mark,foot.X+.5f,.094f,foot.Z+.5f);
                Put(mark,head.X+.5f,.094f,head.Z+.5f);
                Put(game.PreviewError==null?"Target":"Deny",side.X+.5f,.09f,side.Z+.5f);
            }
            var active = game.Selected?.Doing;
            if (!game.Hidden && active!=null && active.Phase!=Phase.Using) Put("Target",active.Target.X+.5f,.091f,active.Target.Z+.5f);
        }

        static float Blend(float a,float b,float t) => a+(b-a)*t;
        static float Ease(float a) { a = Math.Clamp(a,0,1); return a*a*(3-2*a); }
        void Actor(Person p, Game game, float dt)
        {
            if (!poses.TryGetValue(p.Id,out var v)) poses.Add(p.Id,v=new Pose());
            var a=p.Doing;
            bool use=a?.Phase==Phase.Using;
            bool eating=use && a.Kind==Order.Eat;
            float t=game.AnimationTime;
            int style=p.Style, outfit=p.Outfit;
            float speed=Math.Max(1,game.Speed);
            float k=v.Fresh ? 1 : 1-MathF.Exp(-dt*17*speed);
            float facing=p.Facing*HalfPi;
            v.Angle+=MathF.Atan2(MathF.Sin(facing-v.Angle),MathF.Cos(facing-v.Angle))*k;
            if (v.Fresh || MathF.Abs(v.X-p.X)>2 || MathF.Abs(v.Z-p.Z)>2) { v.X=p.X; v.Z=p.Z; }
            float dx=p.X-v.X, dz=p.Z-v.Z;
            v.X+=dx*k; v.Z+=dz*k;
            v.Cycle+=MathF.Sqrt(dx*dx+dz*dz)*k*(style==0?4.47f:4.89f);
            v.Walking=Blend(v.Walking,p.Stride>0?1:0,k);
            v.Lying=Blend(v.Lying,use && a.Kind==Order.Sleep?Ease(a.Elapsed/23f)*Ease((a.Duration-a.Elapsed)/24f):0,k);
            v.Fresh=false;
            if(a?.Kind==Order.Sleep) v.Bed=game.State.BedByKey(a.BedKey);
            var bed=v.Bed.Foot;
            float blanket=Ease((v.Lying-.91f)/.08f);
            if(blanket>0)
            {
                var place=Y(v.Bed.Direction*HalfPi)*T(bed.X+.5f,0,bed.Z+.5f);
                float rise=.006f*MathF.Sin(t*1.52f+p.Id);
                Put("Quilt"+outfit,M.CreateScale(1,1,blanket)*T(0,rise,.5f-.85f*(1-blanket))*place);
                for(int shoe=-1;shoe<=1;shoe+=2)
                    Put("Boot",Y(-HalfPi+.14f*shoe)*T(-.725f,.066f,.024f+shoe*.114f)*place);
            }
            float floor=(p.X>=8 && p.X<15 && p.Z>=11 && p.Z<16 || p.X>=10.5f && p.X<12.5f) ? .054f:0;
            var dir=Rules.Directions[v.Bed.Direction];
            float x=Blend(v.X,bed.X+.5f-dir.X*.4f,v.Lying), z=Blend(v.Z,bed.Z+.5f-dir.Z*.4f,v.Lying);
            float stride=MathF.Sin(v.Cycle)*v.Walking;
            bool production=a?.Kind==Order.Production;
            var d=game.State.District;
            var rider=d?.Rider(p.Id);
            bool passenger=rider!=null && rider.Arrived && !rider.Left && p.Stride==0 && p.At==District.Seat(rider.Seat);
            bool cold=passenger && rider.Warmth<52;
            bool townWork=a?.Kind==Order.TownWork;
            bool carrying=(townWork && (Tasks.Get(a.Repair).Boards>0 || Tasks.Get(a.Repair).Parts>0) ||
                a?.Kind==Order.BuildBed) && a.Stage==1 && !use;
            bool sitting=use && a.Kind==Order.Break && a.Target==Rules.Seat;
            v.Seated=Blend(v.Seated,passenger?1:0,Math.Min(1,dt*6*speed));
            float sit=sitting ? Ease(a.Elapsed/17f)*Ease((a.Duration-a.Elapsed)/18f):v.Seated;
            bool talking=use && a.Kind==Order.Talk;
            bool announcing=d!=null && !d.Settled && d.Answer<0 && RouteStories.Scenes[d.Chapter].Speaker==p.Id;
            bool waiting=d!=null && !passenger && (a==null || a.Phase==Phase.Waiting) && p.Stride==0;
            v.AtRest=Blend(v.AtRest,waiting?1:0,dt==0 && waiting && t==0?1:Math.Min(1,dt*6*speed));
            float rest=v.AtRest;
            float glance=rest*Ease((MathF.Cos(.63f*t+.86f*p.Id)-.42f)*2.1f);
            float weight=rest*MathF.Sin(.86f*t+p.Id*1.72f);
            bool dismantling=production && game.State.Shop.Scrapping;
            bool working=use && (a.Kind==Order.Work || dismantling || a.BedWork && a.Stage==1 || townWork && a.Stage==1 && a.Repair!=Repair.Tea && a.Repair!=Repair.Kitchen && a.Repair!=Repair.Escort);
            bool sawing=production && use && game.State.Shop.Step==JobStep.Saw &&
                (!game.State.Shop.Quiet || !game.State.People.Exists(q=>q.Doing?.Kind==Order.Sleep));
            bool carry=production && (game.State.Shop.Step==JobStep.Supply || game.State.Shop.Step==JobStep.Deliver);
            bool lifting=use && (a.Kind==Order.Haul || a.BedWork && a.Stage==0 || production && !sawing && !dismantling && game.State.Shop.Step!=JobStep.Saw);
            float action=MathF.Sin(t*(sawing?8.6f:10.4f)+p.Id);
            float speech=MathF.Sin(t*4.4f+.9f*p.Id);
            float tired=Math.Max(0,55-p.Energy)/55f;
            float attention=passenger?.33f*MathF.Sin(t*.83f+p.Id):talking?.04f*speech:.12f*MathF.Sin(t*.73f+p.Id)*MathF.Sin(t*.96f+.2f);
            float lean=working?.24f+.10f*action:sawing?.39f+.1f*action:lifting?.54f*MathF.Sin(a.Elapsed*MathF.PI/a.Duration):.078f*v.Walking+.10f*tired;
            if(passenger) lean=.19f+.096f*speech;
            lean+=rest*.046f*tired+.053f*glance;
            attention+=.37f*glance*(p.Id%2==0?1:-1);
            float breathe=(cold?.014f:.007f)*MathF.Sin(t*(cold?18:2.83f)+p.Id);
            float shift=(1-v.Walking)*(.014f*MathF.Sin(.994f*t+p.Id));
            float bob=-.038f*stride*stride;
            var anchor = T(shift+.022f*stride,bob-.264f*sit,(sitting?-.926f:-.019f)*sit)*X(-v.Lying*HalfPi)*Y(Blend(v.Angle,MathF.PI+v.Bed.Direction*HalfPi,v.Lying))*T(x,floor+v.Lying*.788f,z);
            var hips=T(0,.841f,0)*anchor;
            var torso=Z(.037f*stride+shift+.048f*weight)*Y(-.1f*stride+.114f*weight+(sawing?.13f*action:0))*X(lean+(eating?.13f:0))*T(0,breathe,0)*hips;
            var head=M.CreateScale(.671f,.717f,.68f)*X(.034f+.14f*tired+(sawing?.24f:talking?.11f*speech:.033f*MathF.Sin(t*2)))*Y(attention+.07f*stride)*T(0,.688f,0)*torso;
            Shade(x,z,.49f,.5f);
            if (!game.Hidden && game.PersonId==p.Id) Put("Mark",x,.094f,z);
            Put("Chest"+outfit,M.CreateScale(style==0?1.06f:.96f,1.14f,1)*torso);
            Put("Neck",M.CreateScale(.84f,1.23f,.84f)*T(0,.395f,0)*torso);
            Put("Head"+style,head);
            Put("Hair"+(game.HairOverride<0?p.Hair:game.HairOverride),head);
            if (style==1 && v.Lying<.7f) Put("Specs",head);
            if(d!=null && v.Lying<.21f)
            {
                if(p.Id==1 || p.Id==5 || p.Id==10 || p.Id==6) Put("WorkCap",head);
                if(p.Id==4 || p.Id==8) Put("Beanie",head);
                if(p.Style==1 && p.Id!=5 || p.Id==8) Put("WoolScarf",torso);
                if(p.Id==5 || p.Id==9 || p.Id==3) Put("MailBag",torso);
            }
            int mood=game.Emotion>=0?game.Emotion:a?.Phase==Phase.Waiting?2:p.Energy<25||v.Lying>.5f?3:eating||talking?1:0;
            float blink=1-Ease((MathF.Cos(t*1.42f+p.Id*2.3f)-.989f)*96);
            if (mood==3) blink*=.48f;
            if (v.Lying>.5f) blink=0;
            v.Emotion=Blend(v.Emotion,mood==2?.38f:mood==3?-.24f:.06f,k);
            Put("Mouth"+mood,head);
            float bite=eating ? Ease(a.Elapsed/18f) : 0;
            float lift=eating ? Ease((a.Elapsed-18)/13f)*Ease((a.Duration-a.Elapsed)/10f) : 0;
            if(carrying) Put("Parcel",T(0,.162f,.374f)*hips);
            if(carry)
            {
                if(game.State.Shop.Step==JobStep.Supply) Put("Parcel",T(0,.162f,.374f)*hips);
                else Put("OrderTable",T(0,-.418f,.558f)*hips);
            }
            for (int i=-1;i<=1;i+=2)
            {
                Put("Eye"+style,M.CreateScale(1,.08f+.92f*blink,1)*Y(i*.28f)*T(i*.093f,-.024f,.189f)*head);
                Put("Brow"+style,Z(i*v.Emotion)*Y(i*.29f)*T(i*.097f,.047f,.193f)*head);
                // Solve hip and knee against a swinging ankle. The support foot stays on the floor.
                float s=stride*i;
                float raise=MathF.Max(0,MathF.Cos(v.Cycle)*i)*v.Walking;
                const float upper=.373f, lower=.371f;
                float forward=.236f*s;
                float down=.736f+bob-.127f*raise;
                float knee=MathF.Acos(Math.Clamp((down*down+forward*forward-upper*upper-lower*lower)/(2*upper*lower),-1f,1f));
                float thighAngle=-MathF.Atan2(forward,down)-MathF.Atan2(lower*MathF.Sin(knee),upper+lower*MathF.Cos(knee));
                thighAngle=Blend(thighAngle,-1.47f,sit);
                knee=Blend(knee,1.39f,sit);
                var thigh=X(thighAngle)*T(i*.101f,0,0)*hips;
                var shin=X(knee)*T(0,-upper,0)*thigh;
                Put("Thigh"+outfit,M.CreateScale(1,1.129f,1)*thigh);
                Put("Shin"+outfit,M.CreateScale(1,1.17f,1)*shin);
                if(blanket==0) Put("Boot",T(0,-.105f,0)*X(-thighAngle-knee+.27f*raise)*T(0,-lower,0)*shin);
                bool building=a?.Kind==Order.Work || working;
                float reach=building ? (i>0 && use ? .71f+.38f*action:.33f) : i==1 ? bite:0;
                float swing=.463f*s-.075f-.93f*reach-.27f*lift;
                float elbow=-.19f-.63f*reach-1.11f*lift-.15f*MathF.Abs(s);
                float bend=-i*.65f*reach;
                if(rest>.01f)
                {
                    float liftHand=announcing && i==1?.66f+.18f*speech:0;
                    bool grip=i==1 && (p.Id==5 || p.Id==9 || p.Id==3);
                    bool shelter=d!=null && d.Rain(game.State.Tick) && !game.ViewMap.Sheltered(p.At);
                    swing=Blend(swing,-.13f-.08f*i*weight-.74f*liftHand-(shelter?.15f:0),rest);
                    elbow=Blend(elbow,grip?-1.73f-liftHand*.47f:shelter?-1.52f-.13f*speech:-.29f-.19f*glance-.94f*liftHand,rest);
                    bend=Blend(bend,-i*(grip?.64f:shelter?.86f:.24f+.18f*liftHand),rest);
                }
                if(passenger) { swing=-.43f+.089f*speech; elbow=cold?-1.61f:-.87f; bend=-i*.51f; }
                if(sitting) { swing=-.53f; elbow=-.72f; }
                if(use && a.Kind==Order.PickFruit && i>0)
                {
                    swing=-2.35f+.42f*speech;
                    elbow=-.63f;
                }
                if(talking) { swing=-.31f+.23f*speech*i; elbow=-.79f-.48f*MathF.Sin(t*3.1f+i); bend=-i*.24f; }
                if(sawing) { swing=i==1 ? -.78f-.37f*action:-.94f; elbow=i==1 ? -.67f+.21f*action:-.38f; bend=-i*.25f; }
                if(lifting) { swing=-.77f; elbow=-.48f; }
                if(v.Lying>.1f)
                {
                    swing=Blend(swing,.12f,v.Lying);
                    elbow=Blend(elbow,-.16f,v.Lying);
                    bend=Blend(bend,-i*.34f,v.Lying);
                }
                if(carry || carrying) { swing=-.18f; elbow=-1.42f; bend=-i*.108f; }
                var arm=X(swing)*Z(i*(.124f+.03f*v.Walking))*T(i*(style==0?.224f:.196f),.379f,0)*torso;
                var forearm=X(elbow)*Z(bend)*T(0,-.267f,0)*arm;
                var hand=T(0,-.265f,0)*forearm;
                Put("Upper"+outfit,M.CreateScale(1,1.125f,1)*arm);
                Put("Sleeve"+outfit,M.CreateScale(1,1.15f,1)*forearm);
                Put(i>0?"RightHand":"Hand",hand);
                if(i==1 && use && a.Kind==Order.PickFruit && a.Elapsed>50) Put("Apple",M.CreateScale(.81f)*hand);
                if(i==1 && passenger && d.Tea>0) Put("Cup",X(1.37f)*hand);
                if(i==1 && working) Put("Hammer",X(1.34f)*T(0,-.063f,.014f)*hand);
                if(i==1 && sawing) Put("Saw",X(1.02f+.13f*action)*T(0,-.098f,.023f)*hand);
                if(i==1 && building && !use) Put("Plank",X(-.42f)*T(.06f,-.05f,.04f)*hand);
                if(i==1 && eating && a.Elapsed>=18)
                    Put(d?.Food.OnPlate==true?"Pie":"Apple",M.CreateScale(.84f-.38f*lift)*T(-.061f,-.096f,.01f)*hand);
            }
        }
    }
}
