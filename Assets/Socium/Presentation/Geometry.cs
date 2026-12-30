using System;
using System.IO;
using System.Text;
using System.Numerics;
using System.Collections.Generic;

namespace Socium
{
    public sealed class Geometry
    {
        public Vector3[] Points, Normals;
        public Vector2[] UV;
        public uint[] Colors;
        public ushort[] Indices;
        public static Dictionary<string,Geometry> Read(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            if (Encoding.ASCII.GetString(r.ReadBytes(6)) != "YARD02") throw new InvalidDataException("Версия моделей");
            int count = r.ReadInt32();
            var models = new Dictionary<string,Geometry>();
            for (int i=0; i<count; i++)
            {
                string key = r.ReadString();
                int n = r.ReadInt32(), len = r.ReadInt32();
                if (n < 1 || n > ushort.MaxValue || len < 3 || len % 3 != 0 || len > 2000000)
                    throw new InvalidDataException(key);
                var g = new Geometry { Points = new Vector3[n], Normals = new Vector3[n], UV = new Vector2[n],
                    Colors = new uint[n], Indices = new ushort[len] };
                for (int j=0; j<n; j++)
                {
                    g.Points[j] = new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    g.Normals[j] = new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    g.UV[j] = new Vector2(r.ReadSingle(),r.ReadSingle());
                    g.Colors[j] = r.ReadUInt32();
                }
                for (int j=0; j<len; j++)
                {
                    ushort v = r.ReadUInt16();
                    if (v >= n) throw new InvalidDataException(key);
                    // Reverse authoring winding for Unity. Desktop flips Z at upload.
                    g.Indices[j % 3 == 0 ? j : j % 3 == 1 ? j+1 : j-1] = v;
                }
                models.Add(key,g);
            }
            if (r.BaseStream.Position != data.Length) throw new InvalidDataException("Размер пакета");
            return models;
        }
    }

    public readonly struct Part
    {
        public readonly string Name;
        public readonly Matrix4x4 Matrix;
        public Part(string name, Matrix4x4 matrix) { Name = name; Matrix = matrix; }
    }

    public sealed class Orbit
    {
        public Vector3 Center = new Vector3(11.85f,.71f,11.87f);
        public float Height = 11.6f, Angle = .54f, Tilt = .73f;
        public Vector3 Right => new Vector3(MathF.Cos(Angle), 0, MathF.Sin(Angle));
        public Vector3 Far => new Vector3(-MathF.Sin(Angle),0,MathF.Cos(Angle));
        public Vector3 Up => Far * MathF.Sin(Tilt) + Vector3.UnitY * MathF.Cos(Tilt);
        public Vector3 Eye => Center - (Far * MathF.Cos(Tilt) - Vector3.UnitY * MathF.Sin(Tilt)) * 40;
        public Vector2 Screen(Vector3 position, Vector2 size)
        {
            var d = position - Center;
            return size * .5f + new Vector2(Vector3.Dot(d,Right),-Vector3.Dot(d,Up)) * (size.Y / Height);
        }
        public Vector3 Ground(Vector2 mouse, Vector2 size)
        {
            var d = (mouse-size*.5f)*(Height/size.Y);
            return new Vector3(Center.X,0,Center.Z) + Right*d.X +
                Far*((Center.Y*MathF.Cos(Tilt)-d.Y)/MathF.Sin(Tilt));
        }
        public void Constrain(int size=24)
        {
            Center = Vector3.Clamp(Center,new Vector3(0,0,0),new Vector3(size,2,size));
            Height = Math.Clamp(Height,2.4f,size>24?54f:30f);
        }
    }
}
