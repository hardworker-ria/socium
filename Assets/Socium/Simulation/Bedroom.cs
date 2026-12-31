using System;

namespace Socium
{
    public sealed partial class World
    {
        string BedroomOrder(Person p,Command cmd)
        {
            var w=State;
            if(w.Shop==null) return "В учебном дворе одна кровать";
            if(cmd.Version!=w.BedVersion) return "Обстановка уже изменилась";
            bool build=cmd.Kind==Order.BuildBed;
            BedPlace bed;
            if(build)
            {
                string error=Grid.BedError(cmd.At,cmd.Index,true);
                if(error!=null) return error;
                bed=new BedPlace { Key=w.BedVersion+1,Foot=cmd.At,Direction=cmd.Index,Building=true };
            }
            else
            {
                bed=w.BedByKey(cmd.Index);
                if(bed.Key<=0) return "Выберите дополнительную кровать";
                if(bed.Building || w.AtBed(bed.Key)!=null) return "Место занято";
                if(cmd.Kind==Order.ClaimBed)
                {
                    if(bed.Resident!=0 && bed.Resident!=p.Id) return "Сначала освободите место от имени владельца";
                    if(bed.Resident==0 && w.ExtraBeds.Exists(b=>b.Resident==p.Id)) return "У меня уже есть своя кровать";
                    bed.Resident=bed.Resident==0?p.Id:0;
                    bed.Cause=Record(p,bed.Resident==0?"Оставляю кровать для всех.":"Теперь у меня своё место. Остальные будут спать на свободных кроватях.",bed.Cause);
                    w.ExtraBeds[w.ExtraBeds.FindIndex(b=>b.Key==bed.Key)]=bed;
                    w.BedVersion++;
                    w.MapVersion++;
                    Wake();
                    return null;
                }
                if(bed.Resident!=0) return "Сначала сделайте кровать общей";
            }
            if(p.Doing!=null && p.Doing.Kind!=Order.Break || p.Queue.Count>0) return "Сначала освободите строителя";
            if(p.Energy<16 || p.Satiety<14) return "Нужен отдых или еда";
            var target=build?Rules.Depot:bed.Side;
            if(!Grid.Path(p.Next,target,scratch)) return "Нет пути к работе";
            EndBreak(p);
            routes[p.Id].Clear();
            p.Doing=new Activity { Kind=cmd.Kind,Operation=cmd.Id,BedKey=bed.Key,Target=target,
                Stage=build?0:1,Duration=build?24:BedPlace.Dismantle,Lease=w.Tick+1200,Phase=Phase.Walking,
                Why=Rules.Label(cmd.Kind),Cause=Record(p,build?
                    "Заберу материалы на складе. На кровать отложены три доски и 45 руб.":
                    "Разберу свободную кровать. Верну две доски.",bed.Cause) };
            w.BedVersion++;
            if(build)
            {
                // Both tiles are reserved immediately so later walls, furniture and paths
                // see the final footprint even while the worker is going to the depot.
                w.ExtraBeds.Add(bed);
                ChangedMap();
            }
            return null;
        }

        void RelinquishBedroom(Person p)
        {
            int index=State.ExtraBeds.FindIndex(b=>b.Resident==p.Id);
            if(index<0) return;
            var bed=State.ExtraBeds[index];
            bed.Resident=0;
            bed.Cause=Record(p,"Смена окончена. Моей кроватью снова можно пользоваться.",bed.Cause);
            State.ExtraBeds[index]=bed;
            State.BedVersion++;
            State.MapVersion++;
            Wake();
        }

        void BedTick(Person p)
        {
            var w=State;
            var a=p.Doing;
            int index=w.ExtraBeds.FindIndex(b=>b.Key==a.BedKey);
            var bed=w.ExtraBeds[index];
            a.Lease=w.Tick+1200;
            if(a.Stage==0)
            {
                p.Facing=2;
                if(++a.Elapsed<a.Duration) return;
                a.Target=bed.Side;
                a.Phase=Phase.Walking;
                a.Stage=1;
                a.Duration=BedPlace.Assembly;
                a.Elapsed=0;
                a.Cause=Record(p,"Доски со мной. Отнесу к месту сборки.",a.Cause);
                return;
            }
            p.Facing=(bed.Direction+1)&3;
            a.Source+=p.WorkRate(w.Tick)+(p.Skill==0?50:0);
            a.Elapsed=a.Source/100;
            if(a.Elapsed<a.Duration) return;
            p.Doing=null;
            p.DecideAt=w.Tick+60;
            p.Energy=Math.Max(0,p.Energy-6);
            w.BedVersion++;
            if(a.Kind==Order.BuildBed)
            {
                w.Planks-=BedPlace.Wood;
                Pay(new Command { Id=a.Operation },BedPlace.Cost,"Крепёж и постель");
                bed.Building=false;
                bed.Cause=Record(p,"Кровать готова. "+Describe(bed)+". Можно оставить общей или закрепить за жителем.",a.Cause);
                w.ExtraBeds[index]=bed;
                w.MapVersion++;
                Wake();
            }
            else
            {
                w.ExtraBeds.RemoveAt(index);
                w.Planks+=BedPlace.Salvage;
                ChangedMap();
                Record(p,"Кровать разобрана. Две доски вернулись на склад.",a.Cause);
            }
        }

        void CancelBedWork(Person p)
        {
            var a=p.Doing;
            State.BedVersion++;
            if(a.Kind==Order.BuildBed)
            {
                State.ExtraBeds.RemoveAll(b=>b.Key==a.BedKey);
                ChangedMap();
                Record(p,"Сборка отменена. Доски и 45 руб. снова доступны.",a.Cause);
            }
            else Record(p,"Разборка отменена. Кровать можно использовать.",a.Cause);
        }

        bool Exposed(Cell cell) => Grid.SameRoom(cell,Workshop.Bench) || Grid.OpenPortal(cell,Workshop.Bench);
        string Describe(BedPlace bed)
        {
            string room=!Grid.Sheltered(bed.Foot)?"Сквозняк":Exposed(bed.Foot)?"Рядом верстак":"Тихая комната";
            return Climate==null?room:room+$", {Climate.At(bed.Foot):0} °C";
        }

        // Explicit clicks reserve that exact place. Free choice compares only the
        // household's beds. Price lost sleep in energy points, then prefer a short walk.
        string ChooseBed(Person p,int key,out BedPlace chosen)
        {
            chosen=default;
            if(key< -1) return "Нет такого места";
            if(key!=-1 || State.ExtraBeds.Count==0)
            {
                chosen=State.BedByKey(key==-1?0:key);
                if(chosen.Key<0 || chosen.Building) return "Кровать ещё не готова или разобрана";
                if(chosen.Resident!=0 && chosen.Resident!=p.Id) return "Это место закреплено за жителем "+State.Find(chosen.Resident).Name;
                var holder=State.AtBed(chosen.Key);
                return holder!=null && holder!=p?"Занято. Сейчас это нужно жителю "+holder.Name:null;
            }
            int best=int.MinValue;
            var shop=State.Shop;
            bool saw=!shop.Quiet && (shop.Step==JobStep.PickUp || shop.Step==JobStep.Supply || shop.Step==JobStep.Saw);
            for(int i=-1;i<State.ExtraBeds.Count;i++)
            {
                var bed=i<0?State.MainBed:State.ExtraBeds[i];
                if(bed.Building || bed.Resident!=0 && bed.Resident!=p.Id) continue;
                var holder=State.AtBed(bed.Key);
                if(holder!=null && holder!=p || Grid.Closed(Edge.Between(bed.Foot,bed.Side)) ||
                    !Grid.Path(p.Next,bed.Side,scratch)) continue;
                int cold=Climate==null?0:Math.Clamp((int)Math.Ceiling(2*(16-Climate.At(bed.Foot)-(p.Outfit==1?4:0))),0,40);
                int loss=cold+(Grid.Sheltered(bed.Foot)?0:28)+(Exposed(bed.Foot)?(saw?32:4):0);
                int score=(bed.Resident==p.Id?8:0)-loss;
                score=score*10-scratch.Count;
                if(score<=best) continue;
                best=score;
                chosen=bed;
            }
            return best==int.MinValue?"Нет свободной кровати с проходом":null;
        }
    }
}
