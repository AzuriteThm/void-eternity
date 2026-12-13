// Executes the production hybrid shader's vertex/fragment functions offscreen.
// Unity ShaderLab import, GL attribute delivery and Game view remain separate checks.
#include <windows.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <d3d11shader.h>
#include <fstream>
#include <iostream>
#include <vector>
#include <string>
#include <stdexcept>
#include <cmath>
#include <cstring>
#define HR(x) do{HRESULT h=(x);if(FAILED(h))throw std::runtime_error(#x);}while(0)
static std::string read(const std::string& p){std::ifstream f(p,std::ios::binary);if(!f)throw std::runtime_error(p);return {std::istreambuf_iterator<char>(f),{}};}
static void replace(std::string& s,const std::string& from,const std::string& to){auto p=s.find(from);if(p==std::string::npos)throw std::runtime_error(from);s.replace(p,from.size(),to);}
struct Vertex{float position[4],origin[2],du[2],dv[2],uvOrigin[2],uvSize[2],mode[2],color[4];};
int main(int argc,char** argv){try{
 if(argc!=4)return 2;std::string shader=read(argv[1]),output=argv[2];int scale=std::stoi(argv[3]),w=320*scale,h=180*scale;
 auto first=shader.find("CGPROGRAM")+9,last=shader.find("ENDCG",first);shader=shader.substr(first,last-first);
 replace(shader,"#include \"UnityCG.cginc\"","");
 replace(shader,"sampler2D _MainTex;","Texture2D sourceTexture; SamplerState sourceSampler;\n#define tex2D(ignored,uv) sourceTexture.SampleLevel(sourceSampler,uv,0)\n");
 ID3D11Device* device=nullptr;ID3D11DeviceContext* ctx=nullptr;D3D_FEATURE_LEVEL level;
 HRESULT created=D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&device,&level,&ctx);
 if(FAILED(created))HR(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_WARP,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&device,&level,&ctx));
 auto compile=[&](const char* entry,const char* target){ID3DBlob* code=nullptr;ID3DBlob* error=nullptr;HRESULT r=D3DCompile(shader.data(),shader.size(),argv[1],nullptr,nullptr,entry,target,D3DCOMPILE_ENABLE_STRICTNESS,0,&code,&error);if(error){std::cerr.write((char*)error->GetBufferPointer(),error->GetBufferSize());error->Release();}HR(r);return code;};
 auto vs=compile("vert","vs_4_0"),ps=compile("frag","ps_4_0");ID3D11VertexShader* vertexShader=nullptr;ID3D11PixelShader* pixelShader=nullptr;
 HR(device->CreateVertexShader(vs->GetBufferPointer(),vs->GetBufferSize(),nullptr,&vertexShader));HR(device->CreatePixelShader(ps->GetBufferPointer(),ps->GetBufferSize(),nullptr,&pixelShader));
 D3D11_INPUT_ELEMENT_DESC elements[8]={{"POSITION",0,DXGI_FORMAT_R32G32B32A32_FLOAT,0,0,D3D11_INPUT_PER_VERTEX_DATA,0}};
 for(int i=0;i<6;i++)elements[i+1]={"TEXCOORD",(UINT)i,DXGI_FORMAT_R32G32_FLOAT,0,(UINT)(16+8*i),D3D11_INPUT_PER_VERTEX_DATA,0};
 elements[7]={"COLOR",0,DXGI_FORMAT_R32G32B32A32_FLOAT,0,64,D3D11_INPUT_PER_VERTEX_DATA,0};
 ID3D11InputLayout* layout=nullptr;HR(device->CreateInputLayout(elements,8,vs->GetBufferPointer(),vs->GetBufferSize(),&layout));
 ID3D11ShaderReflection* reflection=nullptr;HR(D3DReflect(ps->GetBufferPointer(),ps->GetBufferSize(),IID_ID3D11ShaderReflection,(void**)&reflection));
 auto globals=reflection->GetConstantBufferByName("$Globals");D3D11_SHADER_BUFFER_DESC description;HR(globals->GetDesc(&description));std::vector<char> constants(description.Size);
 auto uniform=[&](const char* name,const float* values,int count){D3D11_SHADER_VARIABLE_DESC v;HR(globals->GetVariableByName(name)->GetDesc(&v));memcpy(constants.data()+v.StartOffset,values,count*4);};
 D3D11_BUFFER_DESC bd={};bd.ByteWidth=description.Size;bd.Usage=D3D11_USAGE_DEFAULT;bd.BindFlags=D3D11_BIND_CONSTANT_BUFFER;ID3D11Buffer* cb=nullptr;HR(device->CreateBuffer(&bd,nullptr,&cb));
 std::vector<unsigned char> pixels(1500*1500*4);for(int y=0;y<1500;y++)for(int x=0;x<1500;x++){int i=(y*1500+x)*4;pixels[i]=(x*13+y*7)%256;pixels[i+1]=(x*3+y*19)%256;pixels[i+2]=y<750?32:224;pixels[i+3]=255;}
 auto texture=[&](int width,int height,UINT flags,void* bytes){D3D11_TEXTURE2D_DESC d={};d.Width=width;d.Height=height;d.MipLevels=d.ArraySize=1;d.Format=DXGI_FORMAT_R8G8B8A8_UNORM;d.SampleDesc.Count=1;d.Usage=D3D11_USAGE_DEFAULT;d.BindFlags=flags;D3D11_SUBRESOURCE_DATA initial={};initial.pSysMem=bytes;initial.SysMemPitch=width*4;ID3D11Texture2D* result=nullptr;HR(device->CreateTexture2D(&d,bytes?&initial:nullptr,&result));return result;};
 auto source=texture(1500,1500,D3D11_BIND_SHADER_RESOURCE,pixels.data()),target=texture(w,h,D3D11_BIND_RENDER_TARGET,nullptr);
 ID3D11ShaderResourceView* sourceView=nullptr;HR(device->CreateShaderResourceView(source,nullptr,&sourceView));ID3D11RenderTargetView* rtv=nullptr;HR(device->CreateRenderTargetView(target,nullptr,&rtv));
 D3D11_SAMPLER_DESC sampler={};sampler.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;sampler.AddressU=sampler.AddressV=sampler.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;sampler.MaxLOD=D3D11_FLOAT32_MAX;ID3D11SamplerState* sam=nullptr;HR(device->CreateSamplerState(&sampler,&sam));
 D3D11_RASTERIZER_DESC raster={};raster.FillMode=D3D11_FILL_SOLID;raster.CullMode=D3D11_CULL_NONE;raster.DepthClipEnable=TRUE;ID3D11RasterizerState* rs=nullptr;HR(device->CreateRasterizerState(&raster,&rs));ctx->RSSetState(rs);
 D3D11_BLEND_DESC blend={};auto& b=blend.RenderTarget[0];b.BlendEnable=TRUE;b.SrcBlend=D3D11_BLEND_SRC_ALPHA;b.DestBlend=D3D11_BLEND_INV_SRC_ALPHA;b.BlendOp=D3D11_BLEND_OP_ADD;b.SrcBlendAlpha=D3D11_BLEND_ONE;b.DestBlendAlpha=D3D11_BLEND_INV_SRC_ALPHA;b.BlendOpAlpha=D3D11_BLEND_OP_ADD;b.RenderTargetWriteMask=D3D11_COLOR_WRITE_ENABLE_ALL;ID3D11BlendState* bs=nullptr;HR(device->CreateBlendState(&blend,&bs));ctx->OMSetBlendState(bs,nullptr,~0u);
 ctx->IASetInputLayout(layout);ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);ctx->VSSetShader(vertexShader,nullptr,0);ctx->PSSetShader(pixelShader,nullptr,0);ctx->VSSetConstantBuffers(0,1,&cb);ctx->PSSetConstantBuffers(0,1,&cb);ctx->PSSetShaderResources(0,1,&sourceView);ctx->PSSetSamplers(0,1,&sam);ctx->OMSetRenderTargets(1,&rtv,nullptr);D3D11_VIEWPORT viewport={0,0,(float)w,(float)h,0,1};ctx->RSSetViewports(1,&viewport);float black[4]={0,0,0,1};ctx->ClearRenderTargetView(rtv,black);
 // Column-major D3D equivalent of the runtime's explicit 320x180 projection.
 float projection[16]={1.f/160,0,0,0,0,-1.f/90,0,0,0,0,1,0,-1,1,0,1};uniform("_CanvasProjection",projection,16);
 float texel[4]={1.f/1500,1.f/1500,1500,1500};uniform("_MainTex_TexelSize",texel,4);
 auto draw=[&](float x,float y,float ux,float uy,float vx,float vy,bool hd,float alpha,const float* clip){
  float determinant=ux*vy-uy*vx,du[2]={vy/determinant,-vx/determinant},dv[2]={-uy/determinant,ux/determinant};
  float l=std::floor(std::fmin(std::fmin(x,x+ux),std::fmin(x+vx,x+ux+vx))),r=std::ceil(std::fmax(std::fmax(x,x+ux),std::fmax(x+vx,x+ux+vx)));
  float t=std::floor(std::fmin(std::fmin(y,y+uy),std::fmin(y+vy,y+uy+vy))),d=std::ceil(std::fmax(std::fmax(y,y+uy),std::fmax(y+vy,y+uy+vy)));
  Vertex vertices[6];int corners[6]={0,1,2,0,2,3};float xy[4][2]={{l,t},{r,t},{r,d},{l,d}};
  for(int i=0;i<6;i++)vertices[i]={{xy[corners[i]][0],xy[corners[i]][1],0,1},{x,y},{du[0],du[1]},{dv[0],dv[1]},{0,1},{1,-1},{hd?1.f:0.f,0},{1,1,1,alpha}};
  D3D11_BUFFER_DESC desc={};desc.ByteWidth=sizeof vertices;desc.Usage=D3D11_USAGE_IMMUTABLE;desc.BindFlags=D3D11_BIND_VERTEX_BUFFER;D3D11_SUBRESOURCE_DATA initial={};initial.pSysMem=vertices;ID3D11Buffer* buffer=nullptr;HR(device->CreateBuffer(&desc,&initial,&buffer));UINT stride=sizeof(Vertex),offset=0;ctx->IASetVertexBuffers(0,1,&buffer,&stride,&offset);
  uniform("_ClipRect",clip,4);ctx->UpdateSubresource(cb,0,nullptr,constants.data(),0,0);ctx->Draw(6,0);buffer->Release();
 };
 float all[4]={0,0,320,180},clip[4]={7.2f,6.4f,77.3f,88.7f};
 draw(10.3f,11.2f,12.4f,0,0,12.8f,false,1,all);
 draw(43.2f,44.4f,23.7f,12.2f,-8.4f,27.1f,false,1,clip);
 draw(180,20,100,0,0,100,true,1,all);
 // Same source jacket in a pixelated card, followed by an overlapping UI layer.
 draw(5,110,155,0,0,18.6f,false,.7f,all);
 draw(200,45,25,0,0,50,false,1,all);
 D3D11_TEXTURE2D_DESC sd;target->GetDesc(&sd);sd.BindFlags=0;sd.Usage=D3D11_USAGE_STAGING;sd.CPUAccessFlags=D3D11_CPU_ACCESS_READ;ID3D11Texture2D* staging=nullptr;HR(device->CreateTexture2D(&sd,nullptr,&staging));ctx->CopyResource(staging,target);D3D11_MAPPED_SUBRESOURCE mapped;HR(ctx->Map(staging,0,D3D11_MAP_READ,0,&mapped));std::ofstream f(output,std::ios::binary);for(int y=0;y<h;y++)f.write((char*)mapped.pData+y*mapped.RowPitch,w*4);ctx->Unmap(staging,0);std::cout<<"PASS: production hybrid shader executed offscreen at "<<w<<"x"<<h<<".\n";return 0;
 }catch(const std::exception& e){std::cerr<<e.what()<<"\n";return 1;}}
