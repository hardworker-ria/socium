namespace Socium
{
    // One small shop, one batch. The batch owns the material even between workers.
    public enum JobStep { Offer, PickUp, Supply, Saw, Load, Deliver, Dismantle }

    public sealed class Workshop
    {
        public const int Wood = 3, DeliveryFee = 3000, AssemblyFee = 6000, Refill = 9600, Bundle = 6;
        public const int ReclaimedWood=2, DismantleWork=280;
        public static readonly Cell Bench = new Cell(9,15), Station = new Cell(9,14);
        public static readonly Cell Serving=new Cell(21,10);
        public bool Furnish, InHall, Resale;
        public int Joiner;
        public int WagesHeld => Scrapping?AssemblyFee:Furnish && Active?AssemblyFee+DeliveryFee:0;
        public JobStep Step;
        public int Lead, Worker, Builder, Porter, Sold, Revision, Progress, LastNet, Scrapped;
        public int Price => 26000 + Sold % 3 * 2000;
        public long Due, Cause, CustomerSpent;
        public string Operation;
        public bool Quiet, Dropped;
        public Cell Cargo;
        public bool Active => Step != JobStep.Offer;
        public bool Scrapping => Step==JobStep.Dismantle;
        public bool CanDismantle => !Resale && (Step==JobStep.Load || Step==JobStep.Deliver);
        public bool Reserved => Step == JobStep.PickUp && !Dropped;
        public int Revenue(long now) => now > Due ? Price*3/5 : Price;
        public int Net(long now) => Revenue(now) - DeliveryFee - AssemblyFee;
        public Cell Destination => Step switch {
            JobStep.PickUp => Dropped ? Cargo : Rules.Depot,
            JobStep.Load => Dropped ? Cargo : Resale?Serving:Station,
            JobStep.Deliver => Furnish?Serving:Rules.Gate,
            JobStep.Dismantle => Dropped?Cargo:Station, _ => Station
        };
        public string Task => Step switch {
            JobStep.PickUp => "Забрать доски",
            JobStep.Supply => "Поднести доски",
            JobStep.Saw => "Собрать стол",
            JobStep.Load => "Забрать стол",
            JobStep.Deliver => Furnish?"Стол в зал":"Доставить стол",
            JobStep.Dismantle => "Разобрать стол", _ => "Взять заказ"
        };
    }
}
