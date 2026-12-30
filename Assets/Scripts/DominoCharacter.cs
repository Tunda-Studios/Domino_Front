using UnityEngine;
using UnityEngine.UI;

// One small vector mesh, shared by portraits, full-body previews and finishers.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class DominoCharacter : MaskableGraphic
{
    static Color C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    static readonly Color Ink=C(0x182338),Ivory=C(0xFFF3D9),Gold=C(0xFFCD33),Green=C(0x008749),Blue=C(0x123FA1);
    static readonly Color[] Complexions={C(0x532E27),C(0x81442D),C(0xAA5F39),C(0xD9915B),C(0xEFB887),C(0xFFD6B6)};
    static readonly Color[] Hair={C(0x201923),C(0x573227),C(0xAB5032),C(0xE9B456),C(0xB9C7CE)};
    static readonly Color[] Eyes={C(0x452922),C(0x97621D),C(0x318069),C(0x377DBC)};
    public static Color Skin(int[] look)=>Complexions[Mathf.Clamp(look[0],0,Complexions.Length-1)];
    int[] look;
    bool portrait;
    float cheer,walk,bounce;
    VertexHelper v;
    public void Configure(int[] values,bool head){
        raycastTarget=false;
        if(!flags)flags=Resources.Load<Texture2D>("CaribbeanFlags");
        look=values;portrait=head;
        SetMaterialDirty();
        SetVerticesDirty();
    }
    public void Cheer(float value){cheer=value;SetVerticesDirty();}
    public void Walk(float phase){walk=phase;SetVerticesDirty();}
    Vector2 P(float x,float y){
        float size=rectTransform.rect.height;
        return portrait?new Vector2(x,y-87)*size/184:new Vector2(x,y+bounce)*size/360;
    }
    void Tri(Vector2 a,Vector2 b,Vector2 c,Color col){
        int i=v.currentVertCount;
        v.AddVert(P(a.x,a.y),col,new Vector2(.9f,.09f));v.AddVert(P(b.x,b.y),col,new Vector2(.9f,.09f));v.AddVert(P(c.x,c.y),col,new Vector2(.9f,.09f));
        v.AddTriangle(i,i+1,i+2);
    }
    void Stroke(float x,float y,float x2,float y2,float width,Color col){
        var a=new Vector2(x,y);var b=new Vector2(x2,y2);
        var n=Vector2.Perpendicular((b-a).normalized)*width*.5f;
        Tri(a-n,a+n,b+n,col);Tri(a-n,b+n,b-n,col);
    }
    void Dot(float x,float y,float w,float h,Color col){
        const int segs=28;
        int center=v.currentVertCount;
        v.AddVert(P(x,y),col,new Vector2(.9f,.09f));
        for(int i=0;i<segs;i++){
            float a=i*Mathf.PI/14f;
            v.AddVert(P(x+w*Mathf.Cos(a),y+h*Mathf.Sin(a)),col,new Vector2(.9f,.09f));
        }
        for(int i=0;i<segs;i++)
            v.AddTriangle(center,center+1+i,center+1+(i+1)%segs);
    }
    // Same stable ordering as wardrobe.nations, including Classic at index zero.
    static readonly int[] Fabric={
        0,0x123FA1,0x008749,0x142B78,0xBB1539,0x058BC2,0x00798B,
        0x104298,0x215345,0x1F4380,0x093C87,0x122B81,0x007335,0x14395D,
        0x087947,0x002654,0x0A298D,0x048554,0x175451,0x16429F,
        0xCE1126,0x008441,0x339AD0,0xECE9D7,0x007E49,0x16367A,0xBD1324,
        0x17348A,0xE7ECEC,0x16479C,0x21805C,0xA3112F,0xC31435,0x213976,0x122985
    };
    static Texture2D flags;
    public override Texture mainTexture=>flags ? flags : Texture2D.whiteTexture;
    static int Nation(int id)=>id>=0 && id<Fabric.Length?id:0;
    static Color Cloth(int code,Color basic)=>code==0?basic:C(Fabric[code]);
    void Badge(int code,float x,float y,float w,float h){
        if(code==0 || !flags)return;
        // Six columns, with inset sampling to keep other patches out of the mip edges.
        int cell=code-1;
        float u=(8+168*(cell%6))/1024f, top=1f-(25+168*(cell/6))/1024f;
        float right=u+158f/1024, bottom=top-118f/1024;
        w=Mathf.Min(w,h*1.6f);
        Stroke(x-w-1,y,x+w+1,y,2*h+2,Ink);
        int i=v.currentVertCount;
        v.AddVert(P(x-w,y-h),Color.white,new Vector2(u,bottom));
        v.AddVert(P(x-w,y+h),Color.white,new Vector2(u,top));
        v.AddVert(P(x+w,y+h),Color.white,new Vector2(right,top));
        v.AddVert(P(x+w,y-h),Color.white,new Vector2(right,bottom));
        v.AddTriangle(i,i+1,i+2);
        v.AddTriangle(i,i+2,i+3);
    }

    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        if(look==null || look.Length<10)return;
        v=mesh;
        bounce=(!portrait && walk!=0f)?Mathf.Abs(Mathf.Sin(walk))*8f:0f;
        var skin=Skin(look);
        bool female=look.Length>13 && look[13]==1;
        Color dark=Color.Lerp(skin,Ink,.26f), hair=Hair[Mathf.Clamp(look[2],0,Hair.Length-1)];
        int cut=Mathf.Clamp(look[1],0,5),eye=Mathf.Clamp(look[3],0,Eyes.Length-1),
            facial=Mathf.Clamp(look[4],0,2),glasses=Mathf.Clamp(look[5],0,2),
            hat=Nation(look[6]),shirt=Nation(look[7]),
            pants=Nation(look[8]),shoes=Nation(look[9]),
            watch=look.Length>10?Mathf.Clamp(look[10],0,2):0,
            chain=look.Length>11?Mathf.Clamp(look[11],0,2):0,
            bangles=look.Length>12?Mathf.Clamp(look[12],0,2):0;
        if(female && cut>=2 && cut<=4){
            for(int side=-1;side<=1;side+=2){
                Dot(side*50,78,26,70,hair);
                Dot(side*57,34,17,32,hair);
            }
        }
        if(cut==3 || cut==4)Dot(0,72,75,84,hair);
        if(cut==5)for(int i=-1;i<=1;i+=2)Dot(i*53,138,30,30,hair);
        if(!portrait){
            float stride=walk!=0f?Mathf.Sin(walk):0f;
            for(int k=-1;k<=1;k+=2){
                float legPhase=stride*k;
                float footX=k*29+legPhase*16f;
                float footY=-145+Mathf.Max(0f,legPhase)*14f;
                float shoeX=k*36+legPhase*16f;
                Stroke(k*22,-48,footX,footY,44,Ink);
                Stroke(k*22,-48,footX,footY,37,Cloth(pants,C(0x39536F)));
                if(pants!=0)Stroke(k*34,-60,k*40+legPhase*14f,footY+11,6,Gold);
                Badge(pants,23*k+legPhase*7f,-87+Mathf.Max(0f,legPhase)*6f,14,10);
                Dot(shoeX,footY-4,33,17,Ink);
                Dot(shoeX,footY,29,15,Cloth(shoes,Ivory));
                Stroke(k*9+legPhase*16f,footY-11,k*65+legPhase*16f,footY-11,7,Ivory);
                Badge(shoes,k*39+legPhase*16f,footY,16,8);
                float armSwing=walk!=0f?-legPhase:0f;
                float wristY=-55+cheer*146+armSwing*18f;
                float ex=k*(68+cheer*24)+armSwing*10f;
                float handX=k*81+armSwing*14f;
                Stroke(k*40,2,ex,wristY*.48f,36,Ink);
                Stroke(k*40,2,ex,wristY*.48f,29,Cloth(shirt,C(0x1CB4A1)));
                Stroke(ex,wristY*.48f,handX,wristY,22,skin);
                Dot(handX,wristY,15,16,skin);
                Dot(handX-k*11,wristY+6,6,8,skin);
                // Stack three slim bands on the opposite arm from the watch.
                if(k==1 && bangles>0){
                    var elbow=new Vector2(ex,wristY*.48f);
                    var hand=new Vector2(handX,wristY);
                    var axis=(hand-elbow).normalized;
                    var side=Vector2.Perpendicular(axis);
                    var center=Vector2.Lerp(elbow,hand,.57f);
                    Color rim=bangles==1?C(0x99521D):C(0x316792);
                    Color metal=bangles==1?Gold:C(0x9AE8FF);
                    for(int band=-1;band<=1;band++){
                        var mid=center+axis*(band*6f);
                        var left=mid-side*12f;
                        var right=mid+side*12f;
                        Stroke(left.x,left.y,right.x,right.y,6f,Ink);
                        Stroke(left.x,left.y,right.x,right.y,4.5f,rim);
                        var shine=mid+side*8f;
                        Stroke(left.x,left.y,shine.x,shine.y,3.5f,metal);
                        var gem=mid+side*(band*3f);
                        Dot(gem.x,gem.y,band==0?2.4f:1.5f,1.5f,Color.white);
                    }
                }
                if(k==-1 && watch>0){
                    float wx=Mathf.Lerp(ex,handX,.78f), wy=Mathf.Lerp(wristY*.48f,wristY,.78f);
                    var perp=Vector2.Perpendicular((new Vector2(handX-ex,wristY-wristY*.48f)).normalized);
                    Color strap=watch==1?Gold:C(0xD8ECFF);
                    Stroke(wx-perp.x*12,wy-perp.y*12,wx+perp.x*12,wy+perp.y*12,11,Ink);
                    Stroke(wx-perp.x*12,wy-perp.y*12,wx+perp.x*12,wy+perp.y*12,8,strap);
                    if(watch==1){
                        Dot(wx,wy,11.5f,11.5f,Ink);
                        Dot(wx,wy,9.5f,9.5f,Gold);
                        Dot(wx,wy,6.5f,6.5f,Ivory);
                        Stroke(wx,wy,wx,wy+4.5f,1.8f,Ink);
                        Stroke(wx,wy,wx+3.5f,wy+1.5f,1.6f,Ink);
                        Dot(wx-2.5f,wy+3f,2f,2f,Color.white);
                    }else{
                        Dot(wx,wy,12f,12f,Ink);
                        Dot(wx,wy,10f,10f,C(0x9AE8FF));
                        for(int d=0;d<6;d++){
                            float a=d*Mathf.PI/3f;
                            Dot(wx+8.2f*Mathf.Cos(a),wy+8.2f*Mathf.Sin(a),1.7f,1.7f,Color.white);
                        }
                        Dot(wx,wy,6.2f,6.2f,Ink);
                        Stroke(wx,wy,wx,wy+4.5f,1.6f,C(0xD8ECFF));
                        Stroke(wx,wy,wx+3.5f,wy+1.5f,1.5f,Color.white);
                        Dot(wx-2.5f,wy+3f,2.2f,2.2f,Color.white);
                    }
                }
            }
            Dot(0,2,51,23,Cloth(shirt,C(0x1CB4A1)));
            float halfShirt=female?42f:48f;
            Stroke(-halfShirt,-29,halfShirt,-29,74,Ink);
            Stroke(4-halfShirt,-28,halfShirt-4,-28,69,Cloth(shirt,C(0x1CB4A1)));
            Stroke(-42,-56,42,-56,6,shirt==0?Ivory:Gold);
            Dot(0,14,18,14,dark);
            if(shirt==0){
                Stroke(0,-12,0,-44,18,Ivory);
                for(int i=-1;i<=1;i++)Dot(i*4,-28+i*10,2,2,Ink);
            }else Badge(shirt,0,-26,38,22);
            if(chain>0){
                Vector2 ChainPt(float t){
                    float inv=1f-t;
                    return new Vector2(-22f*inv*inv+22f*t*t,10f*inv*inv-116f*inv*t+10f*t*t);
                }
                const int segs=12;
                Color metal=chain==1?Gold:C(0xDCE8F2);
                for(int s=0;s<segs;s++){
                    var a=ChainPt(s/(float)segs);
                    var b=ChainPt((s+1)/(float)segs);
                    Stroke(a.x,a.y,b.x,b.y,8.5f,Ink);
                }
                for(int s=0;s<segs;s++){
                    var a=ChainPt(s/(float)segs);
                    var b=ChainPt((s+1)/(float)segs);
                    Stroke(a.x,a.y,b.x,b.y,5.5f,metal);
                }
                for(int s=1;s<segs;s++){
                    var pt=ChainPt(s/(float)segs);
                    if(chain==1) Dot(pt.x,pt.y,2.2f,2.2f,Color.Lerp(Gold,Ivory,.38f));
                    else Dot(pt.x,pt.y,2.6f,2.6f,s%2==0?Color.white:C(0x9AE8FF));
                }
                if(chain==1){
                    Dot(0,-28,10.5f,11.5f,Ink);
                    Dot(0,-28,8.2f,9.2f,Gold);
                    Dot(0,-28,4.5f,5.2f,Color.Lerp(Gold,Ivory,.45f));
                    Dot(-2.5f,-24.5f,2f,2f,Color.white);
                }else{
                    Dot(0,-28,11.5f,11.5f,Ink);
                    Dot(0,-28,9.5f,9.5f,C(0xDCE8F2));
                    Dot(0,-28,7f,7f,C(0x9AE8FF));
                    Dot(0,-28,4.2f,4.2f,Color.white);
                    Stroke(-8,-28,8,-28,1.8f,Color.white);
                    Stroke(0,-36,0,-20,1.8f,Color.white);
                }
            }
        }
        for(int k=-1;k<=1;k+=2)Dot(58*k,78,14,18,dark);
        float faceRadius=female?56f:60f;
        Dot(0,85,faceRadius+3,68,Ink);Dot(0,85,faceRadius,65,skin);
        Dot(0,72,54,50,skin);
        if(cut!=0){
            Dot(0,123,61,33,hair);
            for(int i=-3;i<=3;i++){
                float x=i*16;
                if(cut==2 || cut==5)Dot(x,125+14*Mathf.Cos(i*.6f),23,23,hair);
                if(cut==3)Dot(x,122+x*.19f,16,20,hair);
                if(cut==4 && Mathf.Abs(i)==3)
                    for(int j=0;j<6;j++)Dot(x*1.24f,115-14*j,10,15,hair);
            }
        }
        for(int k=-1;k<=1;k+=2){
            float x=k*24;
            if(female){
                Stroke(x-12,104,x,109,4,hair);
                Stroke(x,109,x+12,104,4,hair);
                Stroke(x+9*k,93,x+19*k,100,3.5f,Ink);
                Stroke(x+10*k,89,x+21*k,93,3.5f,Ink);
                Dot(58*k,64,5,6,Gold);
            }else Stroke(x-12,104-k*2,x+12,104+k*2,6,hair);
            Dot(x,85,14,16,Ivory);Dot(x,84,10,12,Eyes[eye]);
            Dot(x,84,6,9,Ink);Dot(x+3,90,3,3,Color.white);
            if(glasses!=0){
                for(int i=0;i<24;i++){
                    float a=i*Mathf.PI/12,b=a+Mathf.PI/12;
                    Stroke(x+20*Mathf.Cos(a),84+19*Mathf.Sin(a),x+20*Mathf.Cos(b),84+19*Mathf.Sin(b),4,Ink);
                }
                if(glasses==2){Dot(x,84,20,18,Ink);Stroke(x-10,83,x+1,95,4,C(0x698FA6));}
                Stroke(-6,85,6,85,4,Ink);
            }
        }
        Dot(0,67,7,4,dark);
        if(facial==2)Dot(0,45,42,27,hair);
        if(female)Dot(0,45,21,14,C(0xAA4053));
        Dot(0,46,19,11,Ink);Stroke(-14,50,14,50,6,Ivory);
        if(facial>0)for(int k=-1;k<=1;k+=2)Dot(k*11,58,14,5,hair);
        if(hat!=0){
            Dot(0,137,67,34,Cloth(hat,Blue));
            Badge(hat,0,138,35,17);
            Stroke(-68,118,75,118,10,Ink);
            Stroke(-65,121,72,121,6,Gold);
        }
        v=null;
    }
}
