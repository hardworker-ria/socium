#version 330
// World only. Alpha encodes height in metres. UI is composed afterwards.
in vec2 fragTexCoord;
uniform sampler2D texture0;
uniform vec4 paper; // rain, wind time, camera height, economy mode
out vec4 finalColor;
float hash(vec2 p) {
    vec3 a=fract(vec3(p.xyx)*vec3(.1031,.103,.0973));
    a+=dot(a,a.yzx+33.33);
    return fract((a.x+a.y)*a.z);
}
float difference(vec4 a, vec4 b) {
    vec3 d=abs(a.rgb-b.rgb);
    return max(3.1*max(b.a-a.a,0.),dot(d,vec3(.23,.43,.14))-.053);
}
float rain(vec2 p,float speed) {
    p.y+=paper.y*speed;
    vec2 cell=floor(p);
    vec2 v=fract(p);
    float h=hash(cell);
    return step(.67,h)*(1.-smoothstep(.01,.15,abs(v.x-.16-h*.64)))*max(0.,1.-abs(v.y-.51)*2.);
}
void main() {
    vec2 uv=fragTexCoord;
    vec2 pixels=vec2(textureSize(texture0,0)), p=uv*pixels;
    vec2 dd=1./pixels;
    vec4 c=texture(texture0,uv);
    float m=0.;
    m=max(m,difference(c,texture(texture0,uv+vec2(dd.x,0))));
    m=max(m,difference(c,texture(texture0,uv+vec2(0,dd.y))));
    m=max(m,difference(c,texture(texture0,uv-vec2(dd.x,0))));
    m=max(m,difference(c,texture(texture0,uv-vec2(0,dd.y))));
    float edge=smoothstep(.082,.27,m);
    float grain=hash(floor(p))-.5;
    float ink=hash(floor(p*.45))-.5;
    vec3 col=c.rgb;
    if(paper.w<.5) {
        float shade=dot(col,vec3(.28,.61,.11));
        float lines=smoothstep(.86,1.,sin((p.x+p.y*.65)*1.57+.56*ink));
        float cross=smoothstep(.92,1.,sin((p.y-p.x*.75)*1.08+ink));
        col-=.038*lines*(1.-smoothstep(.18,.47,shade))+.023*cross*(1.-smoothstep(.09,.26,shade));
        col=mix(col,floor(col*29.+.54)/29.,.35);
    }
    col=mix(col,col*.36+vec3(.027,.02,.018),edge*(.95+.19*ink));
    vec2 radial=uv-.5;
    col*=1.067-.372*dot(radial,radial);
    col+=.036*grain+.018*ink;
    if(paper.x>.0) {
        float gust=.48+.31*sin(.79*paper.y)+.21*sin(1.83*paper.y+.8);
        vec2 drops=(p-.5*pixels)*clamp(sqrt(paper.z/14.),.77,1.26);
        drops.x-=drops.y*(.054+.105*gust);
        float wet=rain(drops/vec2(9.,27.),22.)+.67*rain(drops/vec2(6.,16.),29.);
        col+=vec3(.78,.89,1.)*wet*paper.x*.146;
    }
    finalColor=vec4(clamp(col,0.,1.),1.);
}
