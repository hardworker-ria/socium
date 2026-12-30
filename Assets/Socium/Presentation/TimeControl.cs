namespace Socium
{
    public sealed partial class Game
    {
        long until;
        public bool Waiting => until>State.Tick;
        bool ToNight => (State.Tick+28800)%86400>=28800 && (State.Tick+28800)%86400<75600;
        public void WaitUntilChange()
        {
            if(Waiting) { until=0; return; }
            if(host!=null || client!=null) { Tell("Ожидание доступно в одиночной игре."); return; }
            if(Server.Pending!=0 || State.Shop?.Active==true || State.Projects>0)
            { Tell("Дождитесь выполнения приказов, стройки и заказа."); return; }
            if(State.Roof.State==Reply.Open)
            { Tell("Сначала решите, что ответить Михаилу."); return; }
            var d=State.District;
            if(d!=null && !d.Settled && (World.ChoiceError(State,0)==null || World.ChoiceError(State,1)==null))
            { Tell("Ответьте соседям или продолжите время обычным ходом."); return; }
            if(Timer.Speed==0) SpeedTo(resume);
            long now=(State.Tick+28800)%86400;
            until=State.Tick+(ToNight?75600:28800)-now;
            if(until<=State.Tick) until+=86400;
            if(d!=null)
            {
                until=d.Start+(d.Settled?d.Dividend?86400:d.Elapsed(State.Tick)<18000?18000:57600:District.Departure);
                if(!d.Settled)
                {
                    if(d.Chapter+1<RouteStories.Scenes.Length) until=d.Start+RouteStories.Scenes[d.Chapter+1].Time;
                    foreach(int at in new[]{3600,7900,12160}) if(d.Start+at>State.Tick && until>d.Start+at) until=d.Start+at;
                    if(d.FireUntil>State.Tick && until>d.FireUntil) until=d.FireUntil;
                }
            }
            Timer.DebtReset();
        }

        // Fast-forward by stepping the same clock, yielding at a bounded interval for input.
        void AdvanceTime(InputFrame input,float seconds)
        {
            if(!Waiting) { Timer.Advance(seconds,Server.Step); return; }
            if(input.Pause || input.Escape || input.Left || input.Right || Server.Pending!=0 || input.Build ||
                input.Load || input.Save || input.Speed>=0 || host!=null || client!=null)
            {
                until=0;
                if(input.Left || input.Right) { input.Left=input.Right=false; Tell("Ожидание прервано."); }
                return;
            }
            if(seconds<=0) return;
            for(int i=0;i<600;i++)
            {
                var district=State.District;
                long last=district?.LastChange??0;
                Server.Step();
                if(district!=null && district.LastChange!=last || State.Roof.State==Reply.Open || State.Tick>=until)
                {
                    bool invite=State.Roof.State==Reply.Open;
                    until=0;
                    if(district!=null && !invite) return;
                    Tell(invite?"Михаил ждёт ответа.":"Сейчас "+Rules.Time(State.Tick)+". Жители продолжали заниматься своими делами.");
                    return;
                }
            }
        }
    }
}
