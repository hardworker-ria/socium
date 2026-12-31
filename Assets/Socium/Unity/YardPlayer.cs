using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using V2 = System.Numerics.Vector2;
using V3 = System.Numerics.Vector3;
using NMatrix = System.Numerics.Matrix4x4;

namespace Socium
{
    public sealed class YardPlayer : MonoBehaviour
    {
        public Game Session { get; private set; }
        readonly Canvas hud = new Canvas();
        readonly Dictionary<string,List<Matrix4x4>> batches = new Dictionary<string,List<Matrix4x4>>();
        readonly Dictionary<int,GUIStyle> styles = new Dictionary<int,GUIStyle>();
        Dictionary<string,Mesh> meshes;
        Material material;
        Font regular, bold;
        Camera eye;
        Vector2 last;
        GUIContent text;
        Light sun;
        AudioSource rain;
        Texture2D white, portraits;
        static Vector3 Convert(V3 v) => new Vector3(v.X,v.Y,v.Z);
        static Matrix4x4 Convert(NMatrix m) => new Matrix4x4(
            new Vector4(m.M11,m.M12,m.M13,m.M14),new Vector4(m.M21,m.M22,m.M23,m.M24),
            new Vector4(m.M31,m.M32,m.M33,m.M34),new Vector4(m.M41,m.M42,m.M43,m.M44));

        void Awake()
        {
            Application.runInBackground=true;
            Session=new Game(Path.Combine(Application.persistentDataPath,"Saves"),Terminus.Create());
            meshes=MeshLibrary.Create();
            material=new Material(Resources.Load<Shader>("YardLit")) { enableInstancing=true };
            foreach(string k in meshes.Keys) batches.Add(k,new List<Matrix4x4>());
            regular=Resources.Load<Font>("OpenSans-Regular");
            bold=Resources.Load<Font>("OpenSans-Bold");
            text=new GUIContent();
            white=Texture2D.whiteTexture;
            portraits=Resources.Load<Texture2D>("Portraits");
            hud.Measure=Measure;
            eye=GetComponentInChildren<Camera>() ?? new GameObject("Двор · камера").AddComponent<Camera>();
            eye.transform.SetParent(transform,false);
            eye.orthographic=true;
            eye.backgroundColor=new Color32(96,106,97,255);
            eye.clearFlags=CameraClearFlags.SolidColor;
            eye.nearClipPlane=.1f;
            eye.farClipPlane=95;
            sun=GetComponentInChildren<Light>() ?? new GameObject("День").AddComponent<Light>();
            sun.transform.SetParent(transform,false);
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.LookRotation(new Vector3(.57f,-1,.52f));
            sun.shadows=LightShadows.Soft;
            sun.intensity=1.1f;
            RenderSettings.sun=sun;
            var player=gameObject.AddComponent<AudioSource>();
            player.playOnAwake=false;
            player.spatialBlend=0;
            if(!UnityEngine.Object.FindFirstObjectByType<AudioListener>()) eye.gameObject.AddComponent<AudioListener>();
            var effects=new Dictionary<string,AudioClip>();
            foreach(var clip in Resources.LoadAll<AudioClip>("")) effects[clip.name]=clip;
            rain=gameObject.AddComponent<AudioSource>();
            rain.loop=true;
            rain.playOnAwake=false;
            if(effects.TryGetValue("Shower",out var shower)) rain.clip=shower;
            Session.Sound+=(name,level)=> { if(level>0 && effects.TryGetValue(name,out var clip)) player.PlayOneShot(clip,level); };
            last=Pointer();
            var args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"--host")>=0) Session.StartHost();
            if(Array.IndexOf(args,"--join")>=0) Session.Join();
        }

        static Vector2 Pointer() => new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);
        InputFrame Read()
        {
            bool Down(KeyCode k) => Input.GetKeyDown(k);
            int Held(KeyCode k) => Input.GetKey(k)?1:0;
            var m=Pointer();
            var delta=m-last;
            int digit=-1;
            for(int i=0;i<=9;i++) if(Down((KeyCode)((int)KeyCode.Alpha0+i))) digit=i;
            last=m;
            return new InputFrame {
                Digit=digit,Hide=Down(KeyCode.Tab),Backspace=Down(KeyCode.Backspace),
                Size=new V2(Screen.width,Screen.height),Mouse=new V2(m.x,m.y),
                Pan=Input.GetMouseButton(2)?new V2(delta.x,delta.y):default,Wheel=Input.mouseScrollDelta.y,
                Left=Input.GetMouseButtonDown(0), Right=Input.GetMouseButtonDown(1),
                Shift=Held(KeyCode.LeftShift)+Held(KeyCode.RightShift)>0, Pause=Down(KeyCode.Space),
                Follow=Down(KeyCode.F), Escape=Down(KeyCode.Escape), Save=Down(KeyCode.F5), Load=Down(KeyCode.F9),
                Build=Down(KeyCode.B), Journal=Down(KeyCode.J), ToggleRoof=Down(KeyCode.R),
                Turn=Held(KeyCode.E)-Held(KeyCode.Q), Move=new V2(Held(KeyCode.D)-Held(KeyCode.A),Held(KeyCode.W)-Held(KeyCode.S)),
                Speed=Down(KeyCode.Alpha1)?1:Down(KeyCode.Alpha2)?2:Down(KeyCode.Alpha4)?4:-1
            };
        }

        void Update()
        {
            if(Screen.height<1 || Screen.width<1) return;
            Session.Frame(Read(),hud,Time.unscaledDeltaTime);
            rain.volume=Session.RainLevel;
            if(rain.clip && rain.volume>0 && !rain.isPlaying) rain.Play();
            if(rain.volume==0 && rain.isPlaying) rain.Stop();
            material.SetFloat("_Daylight",Session.Sun);
            var effects=Session.Weather;
            material.SetVector("_Town",new Vector4(effects.X,effects.Y,effects.Z,effects.W));
            material.SetFloat("_HomePower",Session.HomePower);
            material.SetFloat("_Wind",Session.AnimationTime);
            var view=Session.Camera;
            eye.transform.position=Convert(view.Eye);
            eye.transform.LookAt(Convert(view.Center));
            eye.orthographicSize=view.Height*.5f;
            foreach (var b in batches.Values) b.Clear();
            foreach (var part in Session.Stage.Parts) batches[part.Name].Add(Convert(part.Matrix));
            var rp=new RenderParams(material) { camera=eye, shadowCastingMode=ShadowCastingMode.On, receiveShadows=true };
            foreach(var pair in batches)
            {
                if(pair.Value.Count==0) continue;
                if(SystemInfo.supportsInstancing && pair.Value.Count<=511)
                    Graphics.RenderMeshInstanced(rp,meshes[pair.Key],0,pair.Value);
                else foreach(var m in pair.Value) Graphics.RenderMesh(rp,meshes[pair.Key],0,m);
            }
        }

        GUIStyle Style(float size,bool strong)
        {
            int pixels=Mathf.RoundToInt(size);
            int key=strong ? -pixels:pixels;
            if(!styles.TryGetValue(key,out var s))
            {
                s=new GUIStyle { font=strong?bold:regular,fontSize=pixels,alignment=TextAnchor.UpperLeft,richText=false };
                s.normal.textColor=Color.white;
                styles.Add(key,s);
            }
            return s;
        }

        float Measure(string s,float size,bool strong)
        {
            text.text=s;
            return Style(size,strong).CalcSize(text).x;
        }

        static Color32 Tint(uint c) => new Color32((byte)(c>>24),(byte)(c>>16),(byte)(c>>8),(byte)c);
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint) return;
            var original=GUI.matrix;
            var originalColor=GUI.color;
            float scale=hud.Scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            foreach(var op in hud.Items)
            {
                GUI.color=Tint(op.Color);
                if(op.Face>0)
                {
                    int i=op.Face-1;
                    GUI.DrawTextureWithTexCoords(new Rect(op.X,op.Y,op.W,op.H),portraits,
                        new Rect((i%8*128+1)/1024f,(5-i/8)*128/768f+1/768f,126/1024f,126/768f));
                }
                else if(op.Text!=null)
                {
                    float x=op.Center?op.X-Measure(op.Text,op.R,op.Bold)*.5f:op.X;
                    GUI.Label(new Rect(x,op.Y,1200,op.R*2),op.Text,Style(op.R,op.Bold));
                }
                else if(op.Line)
                {
                    var before=GUI.matrix;
                    Vector2 d=new Vector2(op.W-op.X,op.H-op.Y);
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,new Vector2(op.X,op.Y));
                    GUI.DrawTexture(new Rect(op.X,op.Y-op.R/2,d.magnitude,op.R),white);
                    GUI.matrix=before;
                }
                else GUI.DrawTexture(new Rect(op.X,op.Y,op.W,op.H),white,ScaleMode.StretchToFill,true,0,GUI.color,0,op.R);
            }
            GUI.matrix=original;
            GUI.color=originalColor;
        }
        void OnDestroy()
        {
            Session?.Dispose();
            if(meshes!=null) foreach(var mesh in meshes.Values) Destroy(mesh);
            if(material!=null) Destroy(material);
        }
    }
}
