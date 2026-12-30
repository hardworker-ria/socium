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
            if(Timer.Speed==0) SpeedTo(resume);
            long now=(State.Tick+28800)%86400;
            until=State.Tick+(ToNight?75600:28800)-now;
            if(until<=State.Tick) until+=86400;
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
                Server.Step();
                if(State.Roof.State==Reply.Open || State.Tick>=until)
                {
                    bool invite=State.Roof.State==Reply.Open;
                    until=0;
                    Tell(invite?"Михаил ждёт ответа.":"Сейчас "+Rules.Time(State.Tick)+". Жители продолжали заниматься своими делами.");
                    return;
                }
            }
        }
    }
}
