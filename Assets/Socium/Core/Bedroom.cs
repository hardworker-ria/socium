using System.Collections.Generic;

namespace Socium
{
    // Key 0 is the movable bed in every legacy world. Added beds get a stable
    // key from the furniture revision, independent of their position in the list.
    public struct BedPlace
    {
        public const int Wood=3, Cost=Wood*Rules.WallPrice, Salvage=2;
        public const int Assembly=260, Dismantle=135;
        public int Key, Direction, Resident;
        public Cell Foot;
        public long Cause;
        public bool Building;
        public Cell Head => Rules.Step(Foot,Direction);
        public Cell Side => Rules.Step(Foot,Direction+3);
        public bool Contains(Cell cell) => cell==Foot || cell==Head;
        public bool Crosses(Edge edge) => edge.Equals(Edge.Between(Foot,Head)) || edge.Equals(Edge.Between(Foot,Side));
    }

    public partial class WorldState
    {
        public List<BedPlace> ExtraBeds=new List<BedPlace>();
        public BedPlace MainBed => new BedPlace { Foot=Bed, Direction=BedDirection };
        public BedPlace BedByKey(int key)
        {
            if(key==0) return MainBed;
            foreach(var bed in ExtraBeds) if(bed.Key==key) return bed;
            return new BedPlace { Key=-1 };
        }
        public Person AtBed(int key)
        {
            foreach(var p in People)
            {
                var a=p.Doing;
                if(a!=null && a.BedKey==key && (a.Kind==Order.Sleep || a.BedWork)) return p;
            }
            return null;
        }
    }
}
