using System;
using System.Collections.Generic;

namespace Socium
{
    public sealed class Batch
    {
        public int Count;
        public double Exposure;
    }

    // One fridge. Keep the oldest lot at the front for meals. A cold night slows
    // further damage but never removes heat exposure already recorded for a lot.
    public sealed class Pantry
    {
        public static readonly Cell Site=new Cell(8,15);
        public const int Delivery=4, Price=115;
        public const double Limit=36000;
        public double Temperature=4;
        public List<Batch> Lots=new List<Batch>();
        public int Revision, Spoiled, Delivered;
        public bool Booked, Paid, OnPlate;
        public int Reserve=>Booked?Delivery:0;
        public int Freshness=>Lots.Count==0?0:(int)Math.Ceiling(100*(1-Lots[0].Exposure/Limit));
        public int Quantity
        {
            get { int total=0; foreach(var lot in Lots) total+=lot.Count; return total; }
        }
        public void Add(int count)
        {
            Lots.Add(new Batch { Count=count });
            Revision++;
        }
        public void Take(int count)
        {
            if(count>Quantity || count<1) throw new InvalidOperationException("Ошибка учёта запасов");
            while(count>0)
            {
                int n=Math.Min(count,Lots[0].Count);
                Lots[0].Count-=n;
                if(Lots[0].Count==0) Lots.RemoveAt(0);
                count-=n;
            }
            Revision++;
        }
        public int Chill(double room,bool supply,int seconds)
        {
            double target=supply?Math.Min(room,4):room;
            double prior=Temperature;
            Temperature+=(target-Temperature)*(1-Math.Exp(-seconds/(supply?520.0:2000.0)));
            int lost=0;
            for(int i=Lots.Count-1;i>=0;i--)
            {
                var lot=Lots[i];
                lot.Exposure+=seconds*Math.Max(0,(prior+Temperature)*.5-7);
                if(lot.Exposure<Limit) continue;
                lost+=lot.Count;
                Lots.RemoveAt(i);
            }
            if(lost!=0)
            {
                Spoiled+=lost;
                Revision++;
                if(Quantity<Reserve) Booked=false;
            }
            return lost;
        }
    }
}
