using System;
using System.Numerics;

namespace Socium
{
    public sealed partial class Game
    {
        int menuBed;
        public bool BedTool=>Tool==Order.MoveBed || Tool==Order.BuildBed;

        bool PickBed(Vector2 mouse)
        {
            float best=Math.Max(19,.74f*viewport.Y/Camera.Height);
            int key=-1;
            void Pick(BedPlace bed)
            {
                float Distance(Cell c) => Vector2.Distance(Project(c.X+.5f,.56f,c.Z+.5f),mouse);
                float distance=Math.Min(Distance(bed.Foot),Distance(bed.Head));
                if(distance>=best) return;
                best=distance;
                key=bed.Key;
            }
            Pick(State.MainBed);
            foreach(var bed in State.ExtraBeds) Pick(bed);
            if(key<0) return false;
            menuBed=key;
            return true;
        }

        string BedConditions(Cell place)
        {
            var map=ViewMap;
            string noise=!map.Sheltered(place)?"Сквозняк":map.SameRoom(place,Workshop.Bench) ||
                map.OpenPortal(place,Workshop.Bench)?"Слышно верстак":"Тихая комната";
            return State.District!=null?noise+$"   /   {Temperature(place):0.0} °C":noise;
        }

        void BedMenu(Person p)
        {
            var w=State;
            var bed=w.BedByKey(menuBed);
            var worker=w.AtBed(menuBed);
            var pos=menuAt/ui.Scale;
            float x=Math.Clamp(pos.X,15,width-292), y=Math.Clamp(pos.Y,65,height-290);
            bool mine=bed.Resident==p.Id;
            bool available=worker==null && (mine || bed.Resident==0);
            bool valid=bed.Key>=0 && menuVersion==w.BedVersion;
            Panel(x,y,276,!valid?78:!available?107:mine?164:202);
            if(!valid)
            {
                ui.Wrap("Место изменилось. Выберите кровать снова.",x+14,y+15,244,15,Muted);
                return;
            }
            string title=bed.Building?"Идёт сборка":bed.Resident==0?"Общая кровать":"Кровать · "+w.Find(bed.Resident).FirstName;
            ui.Label(title,x+14,y+12,17,Ink,true);
            ui.Label(BedConditions(bed.Foot),x+14,y+40,14,Gold);
            if(!available)
            {
                ui.Label(worker==null?"Свободно только для владельца":worker.FirstName+"   /   "+Task(worker),x+14,y+72,13,Muted);
                return;
            }
            ui.Label(mine?"Свой уголок даёт +8 к комфорту":"Можно оставить общей",x+14,y+63,13,Muted);
            if(Button("Поспать",x+12,y+88,252,31,true)) Send(Order.Sleep,keys.Shift);
            if(Button(mine?"Сделать общей":"Закрепить · "+p.FirstName,x+12,y+124,252,31))
                Send(Order.ClaimBed,index:menuBed);
            if(!mine && Button("Разобрать   /   +2 доски",x+12,y+160,252,31)) Send(Order.DismantleBed,index:menuBed);
        }
    }
}
