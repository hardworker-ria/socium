using System;

namespace Socium
{
    public sealed partial class Game
    {
        void Nameplates()
        {
            if(Camera.Height<5 || Camera.Height>18 || Tool!=Order.None) return;
            foreach(var who in State.People)
            {
                var d=State.District;
                if(d!=null && who.Owner!=1 && d.Settled) continue;
                bool asleep=who.Doing?.Kind==Order.Sleep && who.Doing.Phase==Phase.Using;
                var side=asleep?State.BedByKey(who.Doing.BedKey).Side:default;
                var point=(asleep?Project(side.X+.5f,.12f,side.Z+.5f):Project(who.X,.02f,who.Z))/ui.Scale;
                if(!asleep)
                {
                    foreach(var q in State.People)
                    {
                        if(q.Doing?.Kind!=Order.Sleep || q.Doing.Phase!=Phase.Using) continue;
                        var head=State.BedByKey(q.Doing.BedKey).Head;
                        var delta=Project(head.X+.5f,1,head.Z+.5f)/ui.Scale-point;
                        if(Math.Abs(delta.X)<51 && Math.Abs(delta.Y-20)<38)
                        {
                            point=Project(who.X,2.1f,who.Z)/ui.Scale;
                            point.Y-=29;
                            break;
                        }
                    }
                }
                float y=point.Y+9;
                if(point.X<(d==null?300:368) || point.X>width-320 || y<54 || y>height-112) continue;
                float span=ui.Measure(who.FirstName,12,true)+21;
                ui.Rect(point.X-span*.5f,y,span,23,0x15191cdf,2);
                ui.Label(who.FirstName,point.X,y+3,12,who==Selected?Gold:Ink,true,true);
                var a=who.Doing;
                if(a?.Phase==Phase.Using) ui.Rect(point.X-span*.5f,y+22,span*a.Elapsed/a.Duration,3,Gold);
            }
        }

        float ShopPanel(float y)
        {
            var w=State;
            var shop=w.Shop;
            var worker=w.Find(shop.Worker);
            bool late=shop.Active && !shop.Scrapping && w.Tick>shop.Due;
            Panel(13,y,253,237);
            ui.Label(shop.Scrapping?"СТОЛ  /  РАЗБОРКА":"СТОЛ  /  ЗАКАЗ "+(shop.Sold+1),26,y+12,13,Gold,true);
            ui.Label(shop.Scrapping?"−60 руб.":shop.Furnish?"−90 руб.":((shop.Active?shop.Revenue(w.Tick):shop.Price)/100+(w.District?.Ad==true?50:0))+" руб.",184,y+10,15,Ink,true);
            if(!shop.Active)
            {
                ui.Label("3 доски   ·   20 мин 50 сек",26,y+40,14,Ink);
                ui.Wrap(shop.Scrapped>0?$"Продано: {shop.Sold}. Разобрано: {shop.Scrapped}. Разборка вернула по две доски.":
                    shop.Sold==0?"Сборка 60 руб., доставка 30. Просрочка снизит цену на 40%.":$"Продано столов — {shop.Sold}. В кассу с прошлого +{shop.LastNet/100} руб.",26,y+65,222,13,Muted,3);
            }
            else
            {
                ui.Label(shop.Scrapping?"Разборка вместо продажи":shop.Furnish?"В зал ожидания":"Срок сдачи",26,y+39,14,Ink,true);
                if(!shop.Furnish && !shop.Scrapping) ui.Label(Rules.Time(shop.Due),196,y+39,14,late?Orange:Muted,true);
                ui.Label(worker==null?"Нужен свободный работник":worker.FirstName+"   /   "+Task(worker),26,y+66,13,Muted);
                if(shop.Scrapping)
                {
                    ui.Rect(26,y+94,222,5,Mint);
                    if(worker?.Doing!=null) ui.Rect(26,y+94,222f*worker.Doing.Elapsed/worker.Doing.Duration,5,Gold);
                }
                else for(int i=1;i<=5;i++)
                {
                    float x=26+(i-1)*46;
                    ui.Rect(x,y+94,42,5,i<(int)shop.Step?Gold:Mint);
                    if(i==(int)shop.Step) ui.Rect(x,y+94,42*(.12f+.88f*(worker?.Doing!=null?(float)worker.Doing.Elapsed/worker.Doing.Duration:0)),5,Gold);
                }
                ui.Label(shop.Scrapping?"Резерв 60 р. / вернутся 2 доски":shop.Furnish?"Оплата при установке":late?"Срок истёк. Цена снижена.":"Осталось "+((shop.Due-w.Tick)/60)+" мин.    /    "+w.Find(shop.Lead).FirstName+" ведёт",26,y+104,12,late?Orange:Muted);
            }
            if(Button(shop.Active?"Назначить на этап":"Взять заказ",23,y+128,232,34,true))
                Send(shop.Active?Order.Assign:Order.Contract);
            if(shop.CanDismantle)
            {
                bool canPay=w.Funds+shop.WagesHeld>=Workshop.AssemblyFee;
                if(Button(canPay?"Разобрать   −60 р. / +2 дос.":"Разобрать: нужно 60 руб.",23,y+167,232,29,false,13))
                {
                    if(canPay) Send(Order.ScrapTable);
                    else Tell("Нужно 60 руб. на оплату сборки");
                }
            }
            else if(Button(shop.Quiet?"Беречь сон   /   да":"Беречь сон   /   нет",23,y+167,232,29,shop.Quiet,13))
                Send(Order.Quiet,index:shop.Quiet?0:1);
            if(Button("Купить 6 досок   /   96 руб.",23,y+201,232,28,false,13)) Send(Order.Timber);
            return y+247;
        }

        void PersonPanel(Person p)
        {
            var w=State;
            float x=width-286;
            bool shift=w.Shop!=null;
            float end=shift?533:432;
            Panel(x,64,273,end-64);
            Portrait(p,x+35,101,1.05f);
            ui.Label(p.Name,x+72,78,17,Ink,true);
            ui.Label(p.Job+"  /  "+p.Age,x+72,103,14,Muted);
            ui.Rect(x+14,137,245,1,0x495053ff);
            ui.Label(Task(p),x+14,146,15,Gold,true);
            ui.Wrap(p.Thought,x+14,170,245,13,Ink,3);
            var active=p.Doing;
            if(active!=null && active.Phase==Phase.Using)
                ui.Rect(x+14,225,245f*active.Elapsed/active.Duration,3,Gold);
            void Stat(string label,int value,int index)
            {
                float y=238+index*24;
                ui.Label(label,x+14,y,13,Muted);
                ui.Rect(x+105,y+6,113,6,0x101619ff);
                ui.Rect(x+105,y+6,1.13f*value,6,value<31?Orange:0x90adacff);
                ui.Label(value.ToString(),x+229,y-1,14,value<31?Rust:Ink,true);
            }
            Stat("Сытость",p.Satiety,0);
            Stat("Силы",p.Energy,1);
            Stat("Комфорт",p.Comfort,2);
            Stat("Общение",p.Social,3);
            float buttons=341;
            if(shift)
            {
                ui.Label($"Темп {p.WorkRate(w.Tick)}%",x+14,buttons+1,13,Ink,true);
                if(p.Wallet==0) ui.Label("Личные   0 руб.",x+120,buttons+1,13,Muted);
                else if(Button($"+{p.Wallet/100} руб. в кассу",x+110,buttons-3,151,24,false,12)) Send(Order.Contribute);
                if(Button("Работа   /   "+new[]{"выкл","обычно","в первую очередь"}[p.Priority],x+12,buttons+26,249,30,p.Priority==2,13))
                    Send(Order.Priority,index:(p.Priority+1)%3);
                if(Button(Meal==Order.Buy?"Купить еду":Meal==Order.ServePie?"Пирожок":"Поесть",x+12,buttons+62,121,31)) Send(Meal);
                if(Button("Лечь спать",x+139,buttons+62,122,31)) Send(Order.Sleep);
                buttons+=100;
            }
            if(Button(p.Autonomous?"Прервать":"Автономия",x+12,buttons,121,34,!p.Autonomous)) Send(p.Autonomous?Order.Stop:Order.Resume);
            if(Button(Follow?"Вернуться":"Следовать",x+139,buttons,122,34,Follow)) Track();
            if(Button("Одежда",x+12,buttons+40,121,35,wardrobe)) wardrobe=!wardrobe;
            if(Button("История",x+139,buttons+40,122,35,journal)) { journal=!journal; history=0; historyCause=0; }

            float y=end+10;
            if(wardrobe)
            {
                Panel(x,y,273,98);
                ui.Label(p.Outfit==0?"Рабочая куртка":"Тёплый свитер",x+15,y+13,16,Ink,true);
                if(Button("Сменить комплект",x+12,y+49,249,36,true)) Send(Order.Outfit);
            }
            else if(p.Queue.Count>0)
            {
                Panel(x,y,273,88);
                ui.Label("Затем · "+Rules.Label(p.Queue[0].Kind),x+15,y+12,14,Ink,true);
                if(Button("Убрать",x+12,y+41,86,33)) Send(Order.Drop);
                if(p.Queue.Count>1 && Button("Последнее вперёд",x+104,y+41,157,33)) Send(Order.Promote,index:p.Queue.Count-1);
            }
            else if(shift)
            {
                var map=ViewMap;
                var current=p.Doing?.Kind==Order.Sleep?w.BedByKey(p.Doing.BedKey):w.ExtraBeds.Find(b=>b.Resident==p.Id);
                var room=current.Key>0?current.Foot:w.Bed;
                bool exposed=map.SameRoom(room,Workshop.Bench) || map.OpenPortal(room,Workshop.Bench);
                Panel(x,y,273,138);
                ui.Label("СПАЛЬНЯ    /    "+map.RoomArea(room)+" кв. м",x+14,y+11,13,Muted,true);
                bool cutting=w.Shop.Step==JobStep.Saw && w.Find(w.Shop.Worker)?.Doing?.Phase==Phase.Using &&
                    !(w.Shop.Quiet && w.People.Exists(q=>q.Doing?.Kind==Order.Sleep));
                string sound=!map.Sheltered(room)?"Сквозняк":!exposed?"За стеной тихо":cutting?"Слышно пилу":"Нет защиты от шума";
                ui.Label(sound,x+14,y+34,15,exposed?Orange:Ink,true);
                var sleeper=w.People.Find(a=>a.Doing?.Kind==Order.Sleep && a.Doing.BedKey==current.Key);
                var last=w.People.Find(a=>a.LastGain>0);
                if(p.LastGain>0) last=p;
                string result=sleeper!=null?sleeper.FirstName+"   /   Под шумом "+sleeper.Doing.Noise+" сек.":
                    last!=null?last.FirstName+"   +"+last.LastGain+" сил"+(last.LastLoss>0?"   Пила "+Rules.Time(last.LastNoise)+"  −"+last.LastLoss:""):"Изолируйте кровать от верстака";
                ui.Label(result,x+14,y+61,13,Muted);
                if(w.District!=null && p.LastCold>0) ui.Label("Из-за холода −"+p.LastCold+" сил",x+14,y+78,12,Orange);
                if(p.LastCold==0 && last!=null && last.Upset(p.Id,w.Tick)) ui.Label("ПКМ по жителю, чтобы извиниться",x+14,y+77,12,Orange);
                if(Button(w.Doors.Contains(new Edge(new Cell(12,12),true))?"Показать зоны шума":"Перегородка   /   5 досок",x+12,y+93,249,33,Tool==Order.Partition,13))
                {
                    if(w.Doors.Contains(new Edge(new Cell(12,12),true))) { acoustics=!acoustics; Roof=false; }
                    else { SetTool(Order.Partition); Roof=false; }
                }
            }
        }

        void ConstructionPanel(float x,float y)
        {
            Panel(x,y-110,774,102);
            void Tab(string title,Order kind,float left,float span)
            {
                if(Button(title,x+left,y-100,span,32,Tool==kind,13)) SetTool(kind);
            }
            Tab("Стена",Order.Build,9,72);
            Tab("Линия",Order.Line,85,66);
            Tab("Комната",Order.Room,155,83);
            Tab("Дверь",Order.Portal,242,67);
            Tab("Демонтаж",Order.Remove,313,92);
            if(State.Training)
            {
                Tab("Перенос кровати",Order.MoveBed,409,138);
                Tab("Пол и крыша",Order.Cover,551,96);
                if(Button(instant?"Мгновенно":"С работой",x+651,y-100,113,32,instant,13)) instant=!instant;
            }
            else
            {
                Tab("Перенос",Order.MoveBed,409,78);
                Tab("+ Кровать",Order.BuildBed,491,87);
                Tab("Пол и крыша",Order.Cover,582,102);
                Tab("Спальня",Order.Partition,688,77);
            }
            if(BedTool && Button("Повернуть   /   R",x+617,y-54,148,34,true,13)) BedRotation=(BedRotation+1)&3;
            int units=Math.Max(1,Preview.Count);
            bool first=(Tool==Order.Line || Tool==Order.Room) && anchor==null;
            string info=Tool==Order.Remove?"Отменить проект или вернуть доску":Tool==Order.MoveBed?("1 × 2 м   /   "+BedRotation*90+"°   /   Кольцо отмечает подход"):
                first?"Укажите начало и конец двумя щелчками":(HoverEdge.Equals(Rules.Door) && Tool==Order.Build?"Закроет выход! ":"")+
                $"{units} м    /    {units} дос.    /    {15*units} руб.    /    Строит "+Selected.FirstName;
            if(Tool==Order.BuildBed)
                info=$"3 дос.    /    45 руб.    /    {BedRotation*90}°    /    "+(State.Inside(Hover)?BedConditions(Hover):"Укажите место");
            if(Tool==Order.Cover)
            {
                int cost=Rules.RoofCost(RoofPreview.Count);
                info=$"Внутри стен    /    {RoofPreview.Count} кв. м    /    {cost} дос.    /    {cost*15} руб.";
            }
            ui.Label(info,x+14,y-58,14,Ink,true);
            ui.Label(!first && PreviewError!=null?PreviewError:Tool==Order.Partition?"ЛКМ на участке подтвердит чертёж с дверью   /   ПКМ отменит":"ЛКМ   Разместить     /     ПКМ   Выйти",x+14,y-34,13,!first && PreviewError!=null?Rust:Muted);
        }
    }
}
