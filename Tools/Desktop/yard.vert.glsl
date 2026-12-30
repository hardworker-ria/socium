#version 330
in vec3 vertexPosition;
in vec3 vertexNormal;
in vec4 vertexColor;
uniform mat4 mvp;
uniform mat4 matModel;
out vec3 worldPos;
out vec3 normal;
out vec4 color;
void main(){
    gl_Position=mvp*vec4(vertexPosition,1.);
    worldPos=(matModel*vec4(vertexPosition,1.)).xyz;
    normal=mat3(matModel)*vertexNormal;
    color=vertexColor;
}
