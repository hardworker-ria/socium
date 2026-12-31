using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace Socium
{
    public static class Wire<T>
    {
        static readonly XmlSerializer Serializer = new XmlSerializer(typeof(T));
        public static byte[] Encode(T value)
        {
            using var s = new MemoryStream();
            Serializer.Serialize(s, value);
            return s.ToArray();
        }
        public static T Decode(byte[] data)
        {
            using var s = new MemoryStream(data);
            using var r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null, MaxCharactersInDocument = 32 * 1024 * 1024 });
            return (T)Serializer.Deserialize(r);
        }
    }

    public static class Saves
    {
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("SOCIUM01");
        public static string Digest(byte[] bytes)
        {
            using var h = SHA256.Create();
            return Convert.ToBase64String(h.ComputeHash(bytes));
        }
        public static void Validate(WorldState w)
        {
            if (w == null || w.Format != Rules.Format || w.Content != Rules.Content)
                throw new NotSupportedException("Другая версия мира. Выберите новый слот.");
            if (w.Stock < 0 || w.Stock > 1 || w.Balance < 0 || w.Seller < 0 || w.AvailableWood < 0 || w.Funds < 0 || w.Tick < 0 ||
                w.ExtraBeds==null || w.BedVersion<0 || w.Roof == null || w.Find(w.Roof.To) == null || w.People.Count == 0 || !w.Inside(w.Bed) ||
                (uint)w.BedDirection>3 || !w.Inside(w.Head) || !w.Inside(w.BedSide)) throw new InvalidDataException("Повреждены данные двора");
            var edges = new HashSet<Edge>();
            foreach (var e in w.Walls)
                if (!w.Inside(e.At) || !w.Inside(e.Other) || !edges.Add(e) || e.Equals(Rules.Door))
                    throw new InvalidDataException("Некорректная стена");
            foreach(var e in w.Doors)
                if(!w.Inside(e.At) || !w.Inside(e.Other) || !edges.Add(e) || e.Equals(Rules.Door))
                    throw new InvalidDataException("Некорректная дверь");
            var roofTiles=new HashSet<Cell>();
            foreach(var cell in w.Cover)
                if(!w.Inside(cell) || Map.MainHouse(cell) || !roofTiles.Add(cell))
                    throw new InvalidDataException("Неверная кровля");
            var grid = new Map(w);
            if(!World.ValidDistrict(w,grid)) throw new InvalidDataException("Повреждены данные посёлка");
            var beds=new HashSet<int>();
            var privateBeds=new HashSet<int>();
            var occupied=new HashSet<Cell> { w.Bed,w.Head,w.BedSide };
            foreach(var bed in w.ExtraBeds)
            {
                if(w.Shop==null || bed.Key<=0 || bed.Key>w.BedVersion || !beds.Add(bed.Key) ||
                    (uint)bed.Direction>3 || !w.Inside(bed.Foot) || !w.Inside(bed.Head) || !grid.Free(bed.Side) ||
                    !occupied.Add(bed.Foot) || !occupied.Add(bed.Head) || !occupied.Add(bed.Side) ||
                    grid.Closed(Edge.Between(bed.Foot,bed.Side)) || grid.Closed(Edge.Between(bed.Foot,bed.Head)) ||
                    w.Doors.Exists(e=>bed.Contains(e.At) || bed.Contains(e.Other)) ||
                    !grid.FurnitureSite(bed.Foot) || !grid.FurnitureSite(bed.Head) ||
                    bed.Resident!=0 && (bed.Building || w.Find(bed.Resident)?.Owner!=1 || !privateBeds.Add(bed.Resident)) ||
                    bed.Building!=(w.AtBed(bed.Key)?.Doing.Kind==Order.BuildBed))
                    throw new InvalidDataException("Повреждено спальное место");
            }
            var bedsInUse=new HashSet<int>();
            var repairs=new HashSet<Repair>();
            var shop=w.Shop;
            if(shop!=null && (!Enum.IsDefined(typeof(JobStep),shop.Step) || w.Find(shop.Lead)==null ||
                shop.Active && !Guid.TryParseExact(shop.Operation,"N",out _) ||
                shop.Worker!=0 && (!shop.Active || w.Find(shop.Worker)?.Doing?.Kind!=Order.Production) ||
                shop.Dropped && (!grid.Free(shop.Cargo) || shop.Step!=JobStep.PickUp && shop.Step!=JobStep.Load && !shop.Scrapping) ||
                (shop.Step==JobStep.Deliver || shop.Step==JobStep.Load || shop.Scrapping) && w.Find(shop.Builder)==null ||
                shop.Scrapped<0 || shop.Scrapping && (shop.Furnish || shop.Resale) ||
                shop.Progress<0 || shop.Progress>=42000 || shop.Step!=JobStep.Saw && shop.Progress!=0))
                throw new InvalidDataException("Повреждён заказ");
            if(shop!=null && (shop.Furnish && (!shop.Active || shop.Resale || shop.InHall) ||
                shop.Resale && shop.Step!=JobStep.Load && shop.Step!=JobStep.Deliver ||
                (shop.InHall || shop.Resale) && (w.District==null || w.Find(shop.Joiner)==null)))
                throw new InvalidDataException("Потерян изготовитель стола");
            var ids = new HashSet<int>();
            var taken = new HashSet<Order>();
            var cells = new HashSet<Cell>();
            foreach (var p in w.People)
            {
                if(p.Away && (p.Owner!=2 || w.District?.Rider(p.Id)?.Boarded!=true || p.Stride!=0 || p.Doing!=null || p.Queue.Count>0))
                    throw new InvalidDataException("Потерян пассажир");
                if (!ids.Add(p.Id) || !p.Away && !cells.Add(p.At) || !grid.Free(p.At) || !grid.Free(p.Next)
                    || (uint)p.Stride >= Rules.Steps || (uint)p.Satiety > 100 || (uint)p.Energy > 100
                    || (p.Stride == 0 ? p.Next != p.At : p.At.Distance(p.Next) != 1 || !cells.Add(p.Next) ||
                        grid.Closed(Edge.Between(p.At,p.Next)))) throw new InvalidDataException("Повреждён житель");
                var a = p.Doing;
                if((uint)p.Priority>2 || p.Wallet<0) throw new InvalidDataException("Неверные данные работника");
                if (a == null) continue;
                if(a.Kind==Order.TownWork && (w.District==null || (uint)((int)a.Repair-1)>=Tasks.All.Length ||
                    !repairs.Add(a.Repair) || (uint)a.Stage>1 || !Guid.TryParseExact(a.Operation,"N",out _) ||
                    a.Target!=(a.Stage==0?Rules.Depot:World.WorkSite(w,Tasks.Get(a.Repair)))) ||
                    a.Kind==Order.Commute && (w.District?.Rider(p.Id)==null || p.Owner!=2))
                    throw new InvalidDataException("Неверное поручение");
                if(a.Kind==Order.Production && (shop==null || shop.Worker!=p.Id || shop.Destination!=a.Target) ||
                    a.Kind==Order.Talk && (w.Find(a.Partner)?.Doing?.Partner!=p.Id || a.Partner==p.Id))
                    throw new InvalidDataException("Потерян участник действия");
                if(a.Kind==Order.Sleep || a.BedWork)
                {
                    var bed=w.BedByKey(a.BedKey);
                    if(p.Owner!=1 || bed.Key<0 || !bedsInUse.Add(bed.Key) ||
                        bed.Building!=(a.Kind==Order.BuildBed) || bed.Resident!=0 && bed.Resident!=p.Id ||
                        a.Target!=(a.BedWork && a.Stage==0?Rules.Depot:bed.Side) ||
                        a.BedWork && (bed.Key==0 || bed.Resident!=0 || !Guid.TryParseExact(a.Operation,"N",out _) ||
                            (uint)a.Stage>1 || a.Source<0 || a.Source/100>=a.Duration ||
                            a.Kind==Order.DismantleBed && (a.Stage!=1 || a.Duration!=BedPlace.Dismantle) ||
                            a.Kind==Order.BuildBed && a.Duration!=(a.Stage==0?24:BedPlace.Assembly)))
                        throw new InvalidDataException("Повреждён резерв кровати");
                }
                if(a.Covering)
                {
                    if(!a.Project || a.Remaining.Count!=0) throw new InvalidDataException("Неверное задание кровельщика");
                    foreach(var cell in a.Tiles)
                        if(!w.Inside(cell) || Map.MainHouse(cell) || !roofTiles.Add(cell))
                            throw new InvalidDataException("Повторный заказ кровли");
                }
                else if(a.Project)
                {
                    if(!edges.Add(a.Site)) throw new InvalidDataException("Два чертежа на одном ребре");
                    foreach(var e in a.Remaining)
                        if(!w.Inside(e.At) || !w.Inside(e.Other) || !edges.Add(e)) throw new InvalidDataException("Повреждён чертёж");
                }
                if ((a.Project && (!Guid.TryParseExact(a.Operation,"N",out _) || !w.Inside(a.Site.At) || !a.Covering && !w.Inside(a.Site.Other)))
                    || !w.Inside(a.Target) || a.Elapsed < 0 || a.Elapsed >= a.Duration ||
                    ((a.Kind == Order.Eat || a.Kind==Order.PickFruit) && !taken.Add(a.Kind)) ||
                    (a.Kind == Order.Eat && w.Stock == 0)) throw new InvalidDataException("Ошибка резерва");
            }
            var operations = new HashSet<string>();
            foreach (var receipt in w.Processed)
                if (!operations.Add(receipt.Id)) throw new InvalidDataException("Повтор команды");
        }

        public static WorldState Load(string path)
        {
            using var f = File.OpenRead(path);
            using var r = new BinaryReader(f);
            if (f.Length > 32*1024*1024 || f.Length < 50) throw new InvalidDataException("Некорректная длина файла");
            foreach (var b in Magic) if (r.ReadByte() != b) throw new InvalidDataException("Это не сохранение SOCIUM");
            int version = r.ReadInt32(), content = r.ReadInt32();
            if ((version != 1 && version != Rules.Format) || content != Rules.Content) throw new NotSupportedException("Несовместимый слот");
            string expected = r.ReadString();
            byte[] data = r.ReadBytes((int)(f.Length - f.Position));
            if (Digest(data) != expected) throw new InvalidDataException("Слот повреждён. Доступна резервная копия.");
            var state = Wire<WorldState>.Decode(data);
            if(state.Format!=version || state.Content!=content) throw new InvalidDataException("Заголовок не соответствует миру");
            // Format 1 had a single bed. Its position and direction are still key 0.
            if(version==1)
            {
                if(state.ExtraBeds.Count!=0 || state.People.Exists(p=>p.Doing!=null && (p.Doing.BedWork || p.Doing.BedKey!=0)))
                    throw new InvalidDataException("Спальные места не соответствуют версии");
                state.Format=Rules.Format;
            }
            Validate(state);
            return state;
        }

        public static void Save(string path, WorldState state)
        {
            Validate(state);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            bool replace = File.Exists(path);
            if (replace) Load(path);
            string temp = path + ".tmp";
            byte[] data = Wire<WorldState>.Encode(state);
            using (var f = File.Create(temp))
            using (var writer = new BinaryWriter(f))
            {
                writer.Write(Magic);
                writer.Write(Rules.Format);
                writer.Write(Rules.Content);
                writer.Write(Digest(data));
                writer.Write(data);
                writer.Flush();
                f.Flush(true);
            }
            Load(temp);
            if (replace) File.Replace(temp, path, path + ".bak");
            else File.Move(temp,path);
        }
    }
}
