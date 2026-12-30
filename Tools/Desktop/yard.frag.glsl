#version 330
in vec3 worldPos;
in vec3 normal;
in vec4 color;
uniform sampler2D texture0;
uniform vec4 contact[24];
out vec4 outputColor;
const vec3 sun=normalize(vec3(-.57,1.,.52));
const vec3 right=normalize(cross(vec3(0.,1.,0.),sun));
const vec3 up=cross(sun,right);
float shadow(vec3 delta, float incidence){
    vec2 uv=vec2(dot(delta,right),dot(delta,up))/34.+.5;
    float z=.5-dot(delta,sun)/40.-.00058-.00078*(1.-incidence);
    float lit=0.;
    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++) {
        vec2 code=texture(texture0,uv+vec2(x,y)/2048.).rg;
        lit+=smoothstep(z-.00031,z+.00031,dot(code,vec2(1.,1./255.)));
    }
    return lit/9.;
}
uniform float daylight;
float hash(vec2 p) {
    vec3 u=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    u+=dot(u,u.yzx+33.33);
    return fract((u.x+u.y)*u.z);
}
float grain(vec2 st) {
    vec2 g=floor(st), f=fract(st);
    f=f*f*(3.-2.*f);
    return mix(mix(hash(g),hash(g+vec2(1.,0.)),f.x),
        mix(hash(g+vec2(0.,1.)),hash(g+vec2(1.,1.)),f.x),f.y);
}
vec3 surface(vec3 c,vec3 p,vec3 n) {
    vec2 uv=abs(n.y)>.54?p.xz:abs(n.x)>.54?p.zy:p.xy;
    float fine=grain(uv*62.)-.5;
    float m=grain(uv*4.)-.5;
    if(p.y<.001) {
        float soil=grain(p.xz*.87)+.33*m+.21*fine;
        float path=1.-smoothstep(.72,1.54,abs(p.x-11.45)+.25*m);
        float dirt=smoothstep(.55,1.08,soil+.41*path);
        c=mix(c,vec3(.48,.387,.284),dirt);
        c*=.81+.41*m+.12*(soil-.5)+.39*fine;
    } else if(p.y<.054 && p.y>.03 && abs(n.y)>.74) {
        if(p.z>11. && p.z<16. && p.x>=8. && p.x<=15.) {
            float rings=grain(vec2(1.5*p.x,128.*p.z+1.37*m));
            c*=.85+.22*(rings-.5)+.12*fine+.11*m;
        } else c*=.84+.23*fine+.18*m;
    } else if(p.y>.1) {
        c*=1.+.055*fine+.042*m;
        if(abs(n.y)<.2 && c.r>.57 && abs(c.r-c.g)<.11)
            c*=.98+.09*m+.1*fine;
    }
    return c;
}
vec3 evening(vec3 c,vec3 p,float day) {
    vec3 delta=p-vec3(14.5,1.63,15.5);
    vec3 work=p-vec3(9.54,1.84,15.);
    float lamp=1./(1.+.39*dot(delta,delta))+.75/(1.+.56*dot(work,work));
    vec3 night=vec3(.29,.393,.585)+vec3(1.3,.81,.32)*lamp;
    return c*mix(night,vec3(1.),day);
}
void main(){
    vec3 n=normalize(normal);
    float ndl=max(0.,dot(n,sun));
    float l=shadow(worldPos-vec3(12.,0.,-12.),ndl);
    vec3 light=mix(vec3(.56,.47,.44),vec3(.80,.86,.92),n.y*.5+.5)+vec3(.35,.29,.19)*ndl*l;
    light+=vec3(.12,.085,.056)*max(dot(n,normalize(vec3(.6,.15,-.4))),0.);
    float shade=1.;
    if(worldPos.y<.10){
        for(int i=0;i<24;i++){
            vec4 c=contact[i];
            vec2 d=(worldPos.xz-c.xy)*c.z;
            float a=max(0.,1.-dot(d,d));
            shade*=1.-c.w*a*a;
        }
    }
    vec3 p=vec3(worldPos.xy,-worldPos.z);
    vec3 base=surface(color.rgb,p,n);
    vec3 srgb=clamp(evening(base*light*shade,p,daylight),0.,1.);
    outputColor=vec4(srgb,1.);
}
