using UnityEngine;
using System.Collections.Generic;

namespace Socium
{
    public static class MeshLibrary
    {
        public static Dictionary<string,Mesh> Create()
        {
            var result = new Dictionary<string,Mesh>();
            var data = Resources.Load<TextAsset>("Yard");
            foreach (var pair in Geometry.Read(data.bytes))
            {
                var g=pair.Value;
                var points=new Vector3[g.Points.Length];
                var normals=new Vector3[points.Length];
                var uv=new Vector2[points.Length];
                var colors=new Color32[points.Length];
                var indices=new int[g.Indices.Length];
                for(int i=0;i<points.Length;i++)
                {
                    var p=g.Points[i];
                    var n=g.Normals[i];
                    uint color=g.Colors[i];
                    points[i]=new Vector3(p.X,p.Y,p.Z);
                    normals[i]=new Vector3(n.X,n.Y,n.Z);
                    uv[i]=new Vector2(g.UV[i].X,g.UV[i].Y);
                    colors[i]=new Color32((byte)color,(byte)(color>>8),(byte)(color>>16),255);
                }
                for(int i=0;i<indices.Length;i++) indices[i]=g.Indices[i];
                var m=new Mesh { name=pair.Key, vertices=points, normals=normals, uv=uv, colors32=colors, triangles=indices };
                m.RecalculateBounds();
                result.Add(pair.Key,m);
            }
            return result;
        }
    }
}
