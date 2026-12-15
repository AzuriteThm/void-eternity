// Offscreen execution of the supplied game's compiled D3D11 pixel shader.
// No window, game launch, process modification, or Unity Player is involved.
#define COBJMACROS
#include <windows.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include <d3d11shader.h>
#include <d3d11sdklayers.h>
#include <fstream>
#include <vector>
#include <string>
#include <stdexcept>
#include <iostream>
#include <cstring>
#define HR(x) do { HRESULT h=(x); if(FAILED(h)) throw std::runtime_error(#x); } while(0)
static std::vector<char> read(const std::string& p) {
    std::ifstream f(p,std::ios::binary); if(!f) throw std::runtime_error(p);
    return {std::istreambuf_iterator<char>(f),std::istreambuf_iterator<char>()};
}
int main(int argc,char** argv) { try {
    if(argc!=2) return 2; std::string root=argv[1];
    ID3D11Device* device=nullptr; ID3D11DeviceContext* ctx=nullptr; D3D_FEATURE_LEVEL level;
    HRESULT created=D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_DEBUG,nullptr,0,D3D11_SDK_VERSION,&device,&level,&ctx);
    if(FAILED(created)) created=D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&device,&level,&ctx);
    if(FAILED(created)) HR(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_WARP,nullptr,0,nullptr,0,D3D11_SDK_VERSION,&device,&level,&ctx));
    // The original level-9 DXBC requires color/UV in hardware registers 0/1.
    const char* vs="struct O{float4 color:TEXCOORD0;float2 uv:TEXCOORD1;float4 pos:SV_POSITION;};O main(uint id:SV_VertexID){O o;float2 p=float2((id<<1)&2,id&2);o.pos=float4(p*float2(2,-2)+float2(-1,1),0,1);o.uv=p;o.color=1;return o;}";
    // Some original shaders optimize the unused vertex colour away, placing
    // texture coordinates in the first hardware input register instead.
    if(std::ifstream(root+"/uv-slot0.txt").good())vs="struct O{float2 uv:TEXCOORD0;float4 pos:SV_POSITION;};O main(uint id:SV_VertexID){O o;float2 p=float2((id<<1)&2,id&2);o.pos=float4(p*float2(2,-2)+float2(-1,1),0,1);o.uv=p;return o;}";
    ID3DBlob *vsCode=nullptr,*errors=nullptr;HR(D3DCompile(vs,strlen(vs),nullptr,nullptr,nullptr,"main","vs_4_0",0,0,&vsCode,&errors));
    ID3D11VertexShader* vertex=nullptr;HR(device->CreateVertexShader(vsCode->GetBufferPointer(),vsCode->GetBufferSize(),nullptr,&vertex));
    auto psCode=read(root+"/original.dxbc");ID3D11PixelShader* pixel=nullptr;HR(device->CreatePixelShader(psCode.data(),psCode.size(),nullptr,&pixel));
    ID3DBlob* disassembly=nullptr;if(SUCCEEDED(D3DDisassemble(psCode.data(),psCode.size(),0,nullptr,&disassembly))){std::ofstream text(root+"/original-disassembly.txt");text.write((char*)disassembly->GetBufferPointer(),disassembly->GetBufferSize());disassembly->Release();}
    ID3D11ShaderReflection* reflection=nullptr;
    HR(D3DReflect(psCode.data(),psCode.size(),IID_ID3D11ShaderReflection,reinterpret_cast<void**>(&reflection)));
    auto globals=reflection->GetConstantBufferByName("$Globals");D3D11_SHADER_BUFFER_DESC desc;HR(globals->GetDesc(&desc));
    std::vector<char> constants(desc.Size);
    auto set=[&](const std::string& name,const std::vector<float>& values){
        D3D11_SHADER_VARIABLE_DESC v;
        if(FAILED(globals->GetVariableByName(name.c_str())->GetDesc(&v))) {
            std::cerr<<"Missing uniform: "<<name<<"; available:";
            for(UINT i=0;i<desc.Variables;i++){D3D11_SHADER_VARIABLE_DESC item;HR(globals->GetVariableByIndex(i)->GetDesc(&item));std::cerr<<" "<<item.Name;}
            if(std::ifstream(root+"/allow-unused.txt").good())return;
            throw std::runtime_error("Original shader uniform lookup failed");
        }
        if(values.size()*4>v.Size)throw std::runtime_error("Uniform size mismatch");
        D3D11_SHADER_TYPE_DESC type;HR(globals->GetVariableByName(name.c_str())->GetType()->GetDesc(&type));
        if(type.Elements>0&&type.Columns==1&&values.size()==type.Elements)
            for(UINT i=0;i<type.Elements;i++)memcpy(constants.data()+v.StartOffset+i*16,&values[i],4);
        else memcpy(constants.data()+v.StartOffset,values.data(),values.size()*4);
    };
    D3D11_BUFFER_DESC bd={};bd.ByteWidth=desc.Size;bd.Usage=D3D11_USAGE_DEFAULT;bd.BindFlags=D3D11_BIND_CONSTANT_BUFFER;
    ID3D11Buffer* cb=nullptr;HR(device->CreateBuffer(&bd,nullptr,&cb));
    auto texture=[&](int w,int h,const std::vector<char>& bytes,UINT flags){
        D3D11_TEXTURE2D_DESC d={};d.Width=w;d.Height=h;d.MipLevels=d.ArraySize=1;d.Format=DXGI_FORMAT_R8G8B8A8_UNORM;d.SampleDesc.Count=1;d.Usage=D3D11_USAGE_DEFAULT;d.BindFlags=flags;
        D3D11_SUBRESOURCE_DATA data={};data.pSysMem=bytes.data();data.SysMemPitch=w*4;
        ID3D11Texture2D* t=nullptr;HR(device->CreateTexture2D(&d,bytes.empty()?nullptr:&data,&t));return t;
    };
    bool palette=std::ifstream(root+"/palette.rgba").good();
    int noiseWidth=64,noiseHeight=64;std::ifstream noiseSize(root+"/noise-size.txt");if(noiseSize.good())noiseSize>>noiseWidth>>noiseHeight;
    auto noise=texture(palette?3:noiseWidth,palette?1:noiseHeight,read(root+(palette?"/palette.rgba":"/noise.rgba")),D3D11_BIND_SHADER_RESOURCE);ID3D11ShaderResourceView* noiseView=nullptr;HR(device->CreateShaderResourceView(noise,nullptr,&noiseView));
    int outputWidth=320,outputHeight=180;std::ifstream outputSize(root+"/output-size.txt");if(outputSize.good())outputSize>>outputWidth>>outputHeight;
    if(outputWidth<1||outputHeight<1||outputWidth>16384||outputHeight>16384)throw std::runtime_error("Invalid output size");
    auto target=texture(outputWidth,outputHeight,{},D3D11_BIND_RENDER_TARGET);ID3D11RenderTargetView* rtv=nullptr;HR(device->CreateRenderTargetView(target,nullptr,&rtv));
    D3D11_TEXTURE2D_DESC sd;target->GetDesc(&sd);sd.BindFlags=0;sd.Usage=D3D11_USAGE_STAGING;sd.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
    ID3D11Texture2D* staging=nullptr;HR(device->CreateTexture2D(&sd,nullptr,&staging));
    ID3D11SamplerState *linear=nullptr,*point=nullptr;D3D11_SAMPLER_DESC sam={};sam.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;sam.AddressU=sam.AddressV=sam.AddressW=D3D11_TEXTURE_ADDRESS_WRAP;sam.MaxLOD=D3D11_FLOAT32_MAX;HR(device->CreateSamplerState(&sam,&linear));
    sam.Filter=D3D11_FILTER_MIN_MAG_MIP_POINT;sam.AddressU=sam.AddressV=sam.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;HR(device->CreateSamplerState(&sam,&point));
    std::string samplerName=palette?"texture__g_StripesPalette":"texture__g_DistortTexture";
    std::ifstream samplerFile(root+"/sampler.txt");if(samplerFile.good())std::getline(samplerFile,samplerName);
    D3D11_SHADER_INPUT_BIND_DESC noiseBinding,baseBinding;bool hasNoise=samplerName!="none";
    if(hasNoise)HR(reflection->GetResourceBindingDescByName(samplerName.c_str(),&noiseBinding));HR(reflection->GetResourceBindingDescByName("texture__gm_BaseTexture",&baseBinding));
    auto noiseSampler=std::ifstream(root+"/noise-point.txt").good()?point:linear;
    if(hasNoise){ctx->PSSetShaderResources(noiseBinding.BindPoint,1,&noiseView);ctx->PSSetSamplers(noiseBinding.BindPoint,1,&noiseSampler);}
    auto baseSampler=std::ifstream(root+"/input-linear.txt").good()?linear:point;
    ctx->PSSetSamplers(baseBinding.BindPoint,1,&baseSampler);
    std::ifstream extraSamplers(root+"/extra-samplers.txt");std::string extraName,extraFile;
    while(extraSamplers>>extraName>>extraFile) {
        int width,height;std::ifstream size(root+"/"+extraFile+"-size.txt");size>>width>>height;
        auto image=texture(width,height,read(root+"/"+extraFile+".rgba"),D3D11_BIND_SHADER_RESOURCE);
        ID3D11ShaderResourceView* view=nullptr;HR(device->CreateShaderResourceView(image,nullptr,&view));
        D3D11_SHADER_INPUT_BIND_DESC binding;HR(reflection->GetResourceBindingDescByName(extraName.c_str(),&binding));
        ctx->PSSetShaderResources(binding.BindPoint,1,&view);ctx->PSSetSamplers(binding.BindPoint,1,&linear);
        view->Release();image->Release();
    }
    ctx->VSSetShader(vertex,nullptr,0);ctx->PSSetShader(pixel,nullptr,0);ctx->PSSetConstantBuffers(0,1,&cb);ctx->OMSetRenderTargets(1,&rtv,nullptr);
    D3D11_RASTERIZER_DESC raster={};raster.FillMode=D3D11_FILL_SOLID;raster.CullMode=D3D11_CULL_NONE;raster.DepthClipEnable=TRUE;
    ID3D11RasterizerState* rasterState=nullptr;HR(device->CreateRasterizerState(&raster,&rasterState));ctx->RSSetState(rasterState);
    D3D11_DEPTH_STENCIL_DESC depth={};depth.DepthEnable=FALSE;depth.DepthFunc=D3D11_COMPARISON_ALWAYS;
    ID3D11DepthStencilState* depthState=nullptr;HR(device->CreateDepthStencilState(&depth,&depthState));ctx->OMSetDepthStencilState(depthState,0);
    D3D11_VIEWPORT vp={0,0,(float)outputWidth,(float)outputHeight,0,1};ctx->RSSetViewports(1,&vp);ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    int caseCount=6;std::ifstream caseFile(root+"/case-count.txt");if(caseFile.good())caseFile>>caseCount;
    if(caseCount<1||caseCount>1000)throw std::runtime_error("Invalid case count");
    for(int frame=0;frame<caseCount;frame++) {
        std::ifstream input(root+"/uniforms"+std::to_string(frame)+".txt");std::string name;int count;
        while(input>>name>>count){std::vector<float> values(count);for(auto& v:values) input>>v;set(name,values);}
        ctx->UpdateSubresource(cb,0,nullptr,constants.data(),0,0);
        for(int kind=0;kind<2;kind++) {
        auto source=texture(320,180,read(root+(kind?"/coordinates.rgba":"/room"+std::to_string(frame)+".rgba")),D3D11_BIND_SHADER_RESOURCE);ID3D11ShaderResourceView* sourceView=nullptr;HR(device->CreateShaderResourceView(source,nullptr,&sourceView));
        const float clear[4]={0,0,0,1};ctx->ClearRenderTargetView(rtv,clear);
        ctx->PSSetShaderResources(baseBinding.BindPoint,1,&sourceView);ctx->Draw(3,0);ctx->CopyResource(staging,target);
        if(frame==0){ID3D11InfoQueue* info=nullptr;if(SUCCEEDED(device->QueryInterface(IID_ID3D11InfoQueue,reinterpret_cast<void**>(&info)))){
            for(UINT64 i=0;i<info->GetNumStoredMessages();i++){SIZE_T size=0;info->GetMessage(i,nullptr,&size);std::vector<char> message(size);auto m=reinterpret_cast<D3D11_MESSAGE*>(message.data());info->GetMessage(i,m,&size);if(m->Severity<=D3D11_MESSAGE_SEVERITY_ERROR)throw std::runtime_error(m->pDescription);}info->Release();}}
        D3D11_MAPPED_SUBRESOURCE mapped;HR(ctx->Map(staging,0,D3D11_MAP_READ,0,&mapped));
        std::ofstream out(root+(kind?"/reference-point":"/reference")+std::to_string(frame)+".rgba",std::ios::binary);
        for(int y=0;y<outputHeight;y++)out.write(static_cast<char*>(mapped.pData)+y*mapped.RowPitch,outputWidth*4);
        ctx->Unmap(staging,0);sourceView->Release();source->Release();
        }
    }
    std::cout<<"PASS: supplied native DXBC executed offscreen on D3D11 ("<<(SUCCEEDED(created)?"hardware":"WARP")<<").\n";
    return 0;
} catch(const std::exception& e){std::cerr<<e.what()<<"\n";return 1;} }
