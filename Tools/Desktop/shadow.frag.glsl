#version 330
in vec3 worldPos;
out vec4 outputColor;
const vec3 sun=normalize(vec3(-.57,1.,.52));
uniform vec3 shadowCenter;
void main(){
    float z=.5-dot(worldPos-shadowCenter,sun)/40.;
    vec2 enc=fract(z*vec2(1.,255.));
    outputColor=vec4(enc.x-enc.y/255.,enc.y,0.,1.);
}
