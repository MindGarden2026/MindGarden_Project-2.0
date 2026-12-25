using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
namespace MindGarden.Daylight {
public static class GroundLighting {
 const int N=1024;
 const float scale=N/18f;
 static void Stamp(float[] map,Vector2 a,Vector2 b,Vector2 c){
  var ab=b-a;var ac=c-a;var d=ab.x*ac.y-ac.x*ab.y;
  if(Mathf.Abs(d)<.00001f)return;
  int x1=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x)))),x2=Mathf.Min(N-1,Mathf.CeilToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
  int y1=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y)))),y2=Mathf.Min(N-1,Mathf.CeilToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))));
  for(int y=y1;y<=y2;y++)for(int x=x1;x<=x2;x++){
   float dx=x+.5f-a.x,dy=y+.5f-a.y,u=(dx*ac.y-dy*ac.x)/d,v=(ab.x*dy-ab.y*dx)/d;
   if(u>=0&&v>=0&&u+v<=1)map[y*N+x]=1;
  }
 }
 static float[] Blur(float[] a,int radius){
  float[] b=new float[a.Length];
  for(int k=0;k<6;k++){
   int step=k%2==0?1:N;
   for(int i=0;i<N;i++){
    float sum=0;int start=step==1?i*N:i;
    for(int j=-radius;j<N;j++){
     if(j+radius<N)sum+=a[start+(j+radius)*step];
     if(j>radius)sum-=a[start+(j-radius-1)*step];
     if(j>=0)b[start+j*step]=sum/(2*radius+1);
    }
   }
   var tmp=a;a=b;b=tmp;
  }
  return a;
 }
 static float J(float x,float y)=>Mathf.PerlinNoise(x+45.3f,y+51.8f);
 [MenuItem("Mind Garden/Daylight/Rebake Ground Light")]
 public static void Bake(){
  var scene=SceneManager.GetActiveScene();
  if(scene.name!="MG16_Daylight")throw new System.InvalidOperationException("Open MG16_Daylight first.");
  var path=Path.GetDirectoryName(scene.path).Replace('\\','/')+"/MG_GroundLight.png";
  Vector3 dir=RenderSettings.sun.transform.forward;
  var soft=new float[N*N];var hard=new float[N*N];var contact=new float[N*N];
  foreach(var root in scene.GetRootGameObjects()){
   if(!new[]{"Char_Player","Pet_Mongi","Canopy","Bench","Moss_and_path","Flowers"}.Contains(root.name))continue;
   foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
    var v=f.sharedMesh.vertices.Select(p=>f.transform.TransformPoint(p)).ToArray();var tri=f.sharedMesh.triangles;
    var sun=v.Select(p=>p-dir*(p.y/dir.y)).Select(p=>new Vector2(p.x+9,p.z+9)*scale).ToArray();
    var flat=v.Select(p=>new Vector2(p.x+9,p.z+9)*scale).ToArray();
    for(int k=0;k<tri.Length;k+=3){
     int a=tri[k],b=tri[k+1],c=tri[k+2];
     Stamp(root.name=="Canopy"?soft:hard,sun[a],sun[b],sun[c]);
     if(Mathf.Min(v[a].y,Mathf.Min(v[b].y,v[c].y))<.14f)Stamp(contact,flat[a],flat[b],flat[c]);
    }
   }
  }
  Blur(soft,6);Blur(hard,2);Blur(contact,3);
  var tex=new Texture2D(N,N,TextureFormat.RGB24,false,true);var colors=new Color32[N*N];
  for(int i=0;i<colors.Length;i++){
   float x=(i%N)/scale,y=(i/N)/scale;
   float noise=J(x*2,y*2)*.65f+.35f*J(x*5,y*5);
   float sky=J(x*.48f,y*.55f)*.48f+J(x*.7f,y*1.5f-.54f*x)*.36f+noise*.16f;
   float shade=Mathf.Max(hard[i],soft[i]*Mathf.SmoothStep(.28f,1.02f,(noise-.17f)*2.1f));
   colors[i]=new Color(shade,Mathf.SmoothStep(0,1,(sky-.31f)*2.72f),contact[i]);
  }
  tex.SetPixels32(colors);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
  AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
  var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.sRGBTexture=false;ti.wrapMode=TextureWrapMode.Clamp;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
 }
}
}

