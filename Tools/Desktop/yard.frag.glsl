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
    vec3 srgb=clamp(color.rgb*light*shade,0.,1.);
    outputColor=vec4(srgb,1.);
}
