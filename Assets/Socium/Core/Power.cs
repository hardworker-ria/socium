namespace Socium
{
    // One substation, one shared emergency feeder and two branches. The portable
    // lantern has a separate battery. Draws are rated electrical input, in W.
    public readonly struct Power
    {
        public const int LampWatts=320, HeatWatts=2600;
        public readonly int Supply, Used;
        public readonly bool Street, Radiator, Reserve;
        public Power(District d)
        {
            Reserve=d.Outage && !d.LineFixed;
            Supply=Reserve?d.Backup?2700:0:4400;
            int left=Supply;
            bool Draw(int watts)
            {
                if(left<watts) return false;
                left-=watts;
                return true;
            }
            if(d.HomeFirst)
            {
                Radiator=Draw(HeatWatts);
                Street=d.Battery || d.Light && Draw(LampWatts);
            }
            else
            {
                Street=d.Battery || d.Light && Draw(LampWatts);
                Radiator=Draw(HeatWatts);
            }
            Used=Supply-left;
        }
    }

    public readonly struct Layer
    {
        public readonly double Thickness, Conductivity;
        public Layer(double metres,double wattsPerMetreKelvin)
        { Thickness=metres; Conductivity=wattsPerMetreKelvin; }
        public double Resistance => Thickness/Conductivity;
        public static readonly Layer Boards=new Layer(.07,.16), Door=new Layer(.035,.16),
            Glass=new Layer(.006,.81), Wool=new Layer(.045,.044), Masonry=new Layer(.23,.72);
    }
}
