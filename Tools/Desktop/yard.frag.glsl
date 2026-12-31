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
    if(any(greaterThan(abs(uv-.5),vec2(.499)))) return 1.;
    float z=.5-dot(delta,sun)/40.-.00058-.00078*(1.-incidence);
    float lit=0.;
    for(int y=0;y<=1;y++) for(int x=0;x<=1;x++) {
        vec2 code=texture(texture0,uv+(vec2(x,y)-.5)/vec2(textureSize(texture0,0))).rg;
        lit+=smoothstep(z-.00031,z+.00031,dot(code,vec2(1.,1./255.)));
    }
    return lit*.25;
}
uniform float daylight;
uniform sampler2D texture1;
float grain(vec2 st) {
    return texture(texture1,(st+.5)/256.).r;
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
uniform vec4 town; // district, evening rain, station lamp, stove
uniform float homePower;
uniform vec2 traffic; // bus, clock
float pool(vec3 p,vec3 at,float radius) {
    vec3 delta=(p-at)/radius;
    return 1./(1.+dot(delta,delta));
}
// One impact at a time in each 0.8 m patch. Move the centre only between waves.
float raindrop(vec2 point,float pixel) {
    vec2 uv=point*1.25, cell=floor(uv);
    float seed=grain(cell*vec2(23.,31.));
    float cycle=traffic.y*(.83+.47*seed)+seed*13.;
    float age=fract(cycle);
    vec2 centre=.24+.52*fract(seed*vec2(13.71,73.23)+floor(cycle)*vec2(.573,.794));
    float wave=length(fract(uv)-centre)-(.018+.235*age);
    float width=.008+1.24*pixel;
    float rim=1.-smoothstep(.0,width,abs(wave));
    float echo=1.-smoothstep(.0,width,abs(wave+.052));
    return (rim+.42*echo)*smoothstep(.03,.16,age)*(1.-smoothstep(.34,.88,age))
        *(1.-smoothstep(.02,.048,pixel));
}

vec3 blockPrint(vec3 base,vec3 p,vec3 n,float lit,float ndl,float shade) {
    float wet=town.y;
    float day=daylight;
    float m=grain(p.xz*1.72)-.5;
    float mottled=grain(p.xz*6.32)-.5;
    bool outside=p.z<8. || p.z>12. || p.x<20. || p.x>26.;
    float water=0., impact=0.;
    float pixel=wet>0.?length(dFdx(p.xz)):0.;
    if(p.y<.026 && p.y>0. && p.z<4.93 && n.y>.78) {
        base*=.98+grain(p.xz*58.)*.18+m*.23+mottled*.27;
        if(wet>0.) {
            // Water gathers in the wheel tracks and near the kerb, leaving the markings readable.
            float rut=min(abs(abs(p.z-1.)-.55),abs(abs(p.z-3.54)-.67));
            float low=grain(p.xz*vec2(.38,.84)+.17*m)+.39*m+.138*mottled;
            low+=.145*(1.-smoothstep(.03,.33,rut))+.21*smoothstep(4.39,4.87,p.z);
            water=smoothstep(.614,.788,low)*(1.-smoothstep(.46,.69,base.r));
            if(water>0.) {
                float streak=grain(p.xz*vec2(3.2,46.)+traffic.y*.47);
                base=mix(base,vec3(.414,.509,.553)+.135*streak,.53*water);
                impact=water*raindrop(p.xz,pixel);
            }
        }
    }
    float band=mix(.53,.87,smoothstep(.19,.28,ndl+(.044*m)));
    vec3 sunColor=vec3(1.,.823,.577);
    vec3 ambient=mix(vec3(.29,.371,.48),vec3(.756,.807,.871),day);
    vec3 key=sunColor*band*lit*smoothstep(.02,.17,ndl)*day*(.71-.48*wet);
    vec3 light=ambient*mix(.64,1.,n.y*.5+.5)+key;
    vec3 c=base*light*(.975+.08*m+.08*mottled)*shade;
    if(p.y<.08 && outside && wet>.0) c*=vec3(.68,.77,.843);
    c=mix(c,vec3(dot(c,vec3(.27,.57,.16))),.128+.056*wet);
    c=vec3(.041,.054,.075)+max(vec3(0.),c-.087)*1.05;
    c+=vec3(.044,.045,.045)*(1.-day)*smoothstep(.2,.8,p.y);
    c+=vec3(.031,.047,.061)*water+vec3(.138,.172,.181)*impact;
    float glow=pool(p,vec3(11.9,1.4,13.7),2.72)*homePower*1.14;
    if(!outside && town.w>.0) {
        float fire=pool(p,vec3(24.5,.84,11.02),1.96)*(1.12+.071*sin(traffic.y*9.));
        glow+=fire;
        if(p.y<1. && p.y>.2 && p.x>24.24 && p.x<24.76 && abs(p.z-11.05)<.05 && base.r>.73) c=vec3(1.,.75,.34);
    }
    if(town.z>.0) {
        float lamp=pool(p,vec3(26.5,3.8,4.15),.62);
        glow+=lamp*2.7;
        vec2 delta=p.xz-vec2(26.5,4.15);
        float cone=.1+max(0.,3.97-p.y)*.87;
        glow+=smoothstep(.0,.73,1.-dot(delta,delta)/(cone*cone))*.844;
        if(p.y<.062) glow+=wet*(.21+water*1.67+impact)*exp(-abs(delta.x+.41*mottled)*2.1-abs(delta.y)*.49)*grain(p.xz*vec2(4.,56.));
        if(lamp>.92 && p.y<4.) c=vec3(1.,.94,.76);
    }
    if(traffic.x>-30.) {
        vec3 delta=p-vec3(traffic.x+4.331,.933,3.551);
        delta.z=abs(delta.z)-.88;
        if(length(delta)<.25) c=vec3(1.,.92,.76);
        if(delta.x>0. && delta.x<6.) {
            float beam=1.-smoothstep(.4,.8+.21*delta.x,abs(delta.z));
            glow+=max(0.,1.-delta.x/6.)*beam*max(0.,1.37-p.y);
        }
        if(p.y<.052) {
            float reflect=exp(-abs(p.z-2.27)*1.61)*(1.-smoothstep(3.,4.46,abs(p.x-traffic.x)));
            c+=reflect*wet*vec3(.28,.069,.009)*grain(p.xz*vec2(4.,53.));
        }
    }
    c+=(vec3(.163,.088,.017)+base*vec3(.93,.571,.173))*glow*(1.-.6*day);
    return c;
}

uniform vec3 shadowCenter;
void main(){
    vec3 n=normalize(normal);
    float ndl=max(0.,dot(n,sun));
    float l=shadow(worldPos-shadowCenter,ndl);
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
    if(town.x>0.) outputColor=vec4(blockPrint(base,p,n,l,ndl,shade),clamp(.02+p.y*.15,.0,1.));
    else outputColor=vec4(srgb,1.);
}
