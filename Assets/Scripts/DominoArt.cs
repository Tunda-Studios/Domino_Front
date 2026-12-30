using UnityEngine;

// Tile faces are drawn once per table, at twice their typical display size.
public sealed class DominoArt : System.IDisposable
{
    public const int FirstFlag=14;
    public static readonly string[] Titles = {
        "Ivory","Lagoon","Ember","Orchid","Midnight","Jade","Crimson",
        "Mango","Coral","Mahogany","Obsidian","Sapphire","Emerald","Royal Gold",
        // Append only. The catalog ID minus FirstFlag indexes the CountryPips atlas.
        "Afghanistan", // af
        "Åland Islands", // ax
        "Albania", // al
        "Algeria", // dz
        "American Samoa", // as
        "Andorra", // ad
        "Angola", // ao
        "Anguilla", // ai
        "Antarctica", // aq
        "Antigua and Barbuda", // ag
        "Argentina", // ar
        "Armenia", // am
        "Aruba", // aw
        "Australia", // au
        "Austria", // at
        "Azerbaijan", // az
        "Bahamas", // bs
        "Bahrain", // bh
        "Bangladesh", // bd
        "Barbados", // bb
        "Belarus", // by
        "Belgium", // be
        "Belize", // bz
        "Benin", // bj
        "Bermuda", // bm
        "Bhutan", // bt
        "Bolivia", // bo
        "Bosnia and Herzegovina", // ba
        "Botswana", // bw
        "Bouvet Island", // bv
        "Brazil", // br
        "British Indian Ocean Territory", // io
        "British Virgin Islands", // vg
        "Brunei", // bn
        "Bulgaria", // bg
        "Burkina Faso", // bf
        "Burundi", // bi
        "Cambodia", // kh
        "Cameroon", // cm
        "Canada", // ca
        "Cape Verde", // cv
        "Caribbean Netherlands", // bq
        "Cayman Islands", // ky
        "Central African Republic", // cf
        "Chad", // td
        "Chile", // cl
        "China", // cn
        "Christmas Island", // cx
        "Cocos (Keeling) Islands", // cc
        "Colombia", // co
        "Comoros", // km
        "Cook Islands", // ck
        "Costa Rica", // cr
        "Côte d'Ivoire (Ivory Coast)", // ci
        "Croatia", // hr
        "Cuba", // cu
        "Curaçao", // cw
        "Cyprus", // cy
        "Czechia", // cz
        "Denmark", // dk
        "Djibouti", // dj
        "Dominica", // dm
        "Dominican Republic", // do
        "DR Congo", // cd
        "Ecuador", // ec
        "Egypt", // eg
        "El Salvador", // sv
        "England", // gb-eng
        "Equatorial Guinea", // gq
        "Eritrea", // er
        "Estonia", // ee
        "Eswatini (Swaziland)", // sz
        "Ethiopia", // et
        "Falkland Islands", // fk
        "Faroe Islands", // fo
        "Fiji", // fj
        "Finland", // fi
        "France", // fr
        "French Guiana", // gf
        "French Polynesia", // pf
        "French Southern and Antarctic Lands", // tf
        "Gabon", // ga
        "Gambia", // gm
        "Georgia", // ge
        "Germany", // de
        "Ghana", // gh
        "Gibraltar", // gi
        "Greece", // gr
        "Greenland", // gl
        "Grenada", // gd
        "Guadeloupe", // gp
        "Guam", // gu
        "Guatemala", // gt
        "Guernsey", // gg
        "Guinea", // gn
        "Guinea-Bissau", // gw
        "Guyana", // gy
        "Haiti", // ht
        "Heard Island and McDonald Islands", // hm
        "Honduras", // hn
        "Hong Kong", // hk
        "Hungary", // hu
        "Iceland", // is
        "India", // in
        "Indonesia", // id
        "Iran", // ir
        "Iraq", // iq
        "Ireland", // ie
        "Isle of Man", // im
        "Israel", // il
        "Italy", // it
        "Jamaica", // jm
        "Japan", // jp
        "Jersey", // je
        "Jordan", // jo
        "Kazakhstan", // kz
        "Kenya", // ke
        "Kiribati", // ki
        "Kosovo", // xk
        "Kuwait", // kw
        "Kyrgyzstan", // kg
        "Laos", // la
        "Latvia", // lv
        "Lebanon", // lb
        "Lesotho", // ls
        "Liberia", // lr
        "Libya", // ly
        "Liechtenstein", // li
        "Lithuania", // lt
        "Luxembourg", // lu
        "Macau", // mo
        "Madagascar", // mg
        "Malawi", // mw
        "Malaysia", // my
        "Maldives", // mv
        "Mali", // ml
        "Malta", // mt
        "Marshall Islands", // mh
        "Martinique", // mq
        "Mauritania", // mr
        "Mauritius", // mu
        "Mayotte", // yt
        "Mexico", // mx
        "Micronesia", // fm
        "Moldova", // md
        "Monaco", // mc
        "Mongolia", // mn
        "Montenegro", // me
        "Montserrat", // ms
        "Morocco", // ma
        "Mozambique", // mz
        "Myanmar", // mm
        "Namibia", // na
        "Nauru", // nr
        "Nepal", // np
        "Netherlands", // nl
        "New Caledonia", // nc
        "New Zealand", // nz
        "Nicaragua", // ni
        "Niger", // ne
        "Nigeria", // ng
        "Niue", // nu
        "Norfolk Island", // nf
        "North Korea", // kp
        "North Macedonia", // mk
        "Northern Ireland", // gb-nir
        "Northern Mariana Islands", // mp
        "Norway", // no
        "Oman", // om
        "Pakistan", // pk
        "Palau", // pw
        "Palestine", // ps
        "Panama", // pa
        "Papua New Guinea", // pg
        "Paraguay", // py
        "Peru", // pe
        "Philippines", // ph
        "Pitcairn Islands", // pn
        "Poland", // pl
        "Portugal", // pt
        "Puerto Rico", // pr
        "Qatar", // qa
        "Republic of the Congo", // cg
        "Réunion", // re
        "Romania", // ro
        "Russia", // ru
        "Rwanda", // rw
        "Saint Barthélemy", // bl
        "Saint Helena, Ascension and Tristan da Cunha", // sh
        "Saint Kitts and Nevis", // kn
        "Saint Lucia", // lc
        "Saint Martin", // mf
        "Saint Pierre and Miquelon", // pm
        "Saint Vincent and the Grenadines", // vc
        "Samoa", // ws
        "San Marino", // sm
        "São Tomé and Príncipe", // st
        "Saudi Arabia", // sa
        "Scotland", // gb-sct
        "Senegal", // sn
        "Serbia", // rs
        "Seychelles", // sc
        "Sierra Leone", // sl
        "Singapore", // sg
        "Sint Maarten", // sx
        "Slovakia", // sk
        "Slovenia", // si
        "Solomon Islands", // sb
        "Somalia", // so
        "South Africa", // za
        "South Georgia", // gs
        "South Korea", // kr
        "South Sudan", // ss
        "Spain", // es
        "Sri Lanka", // lk
        "Sudan", // sd
        "Suriname", // sr
        "Svalbard and Jan Mayen", // sj
        "Sweden", // se
        "Switzerland", // ch
        "Syria", // sy
        "Taiwan", // tw
        "Tajikistan", // tj
        "Tanzania", // tz
        "Thailand", // th
        "Timor-Leste", // tl
        "Togo", // tg
        "Tokelau", // tk
        "Tonga", // to
        "Trinidad and Tobago", // tt
        "Tunisia", // tn
        "Turkey", // tr
        "Turkmenistan", // tm
        "Turks and Caicos Islands", // tc
        "Tuvalu", // tv
        "Uganda", // ug
        "Ukraine", // ua
        "United Arab Emirates", // ae
        "United Kingdom", // gb
        "United States", // us
        "United States Minor Outlying Islands", // um
        "United States Virgin Islands", // vi
        "Uruguay", // uy
        "Uzbekistan", // uz
        "Vanuatu", // vu
        "Vatican City (Holy See)", // va
        "Venezuela", // ve
        "Vietnam", // vn
        "Wales", // gb-wls
        "Wallis and Futuna", // wf
        "Western Sahara", // eh
        "Yemen", // ye
        "Zambia", // zm
        "Zimbabwe", // zw
    };
    readonly Sprite[,,] faces = new Sprite[Titles.Length,7,7];
    public readonly Sprite Panel;
    public readonly Sprite Felt;
    public readonly Sprite Glow;
    static readonly Color Ink = new Color32(23,38,46,255);
    static readonly Color Ivory = new Color32(255,249,226,255);

    public DominoArt()
    {
        Glow = Draw(128,128,(x,y)=>{
            float dx=x-64f, dy=y-64f;
            float r=Mathf.Sqrt(dx*dx+dy*dy)/64f;
            float a=Mathf.Clamp01((1f-r)*1.95f);
            return new Color(1,1,1,a*a);
        },0,false);
        Panel = Draw(48,48,(x,y) => Rounded(Color.white,x,y,48,48,19),20,false);
        Felt = Draw(128,128,(x,y) => {
            float dx=x-64f, dy=y-64f;
            float d = Mathf.Sqrt(dx*dx+dy*dy)/87.5f;
            return Color.Lerp(new Color32(23,101,91,255),new Color32(6,43,47,255),d);
        },0,false);
    }

    static Color Rounded(Color c,float x,float y,int w,int h,float r)
    {
        float dx = Mathf.Max(0,Mathf.Abs(x-w*.5f)-w*.5f+r);
        float dy = Mathf.Max(0,Mathf.Abs(y-h*.5f)-h*.5f+r);
        c.a = Mathf.Clamp01(r-Mathf.Sqrt(dx*dx+dy*dy));
        return c;
    }

    static Sprite BuildSprite(int w,int h,Color32[] colors,int border=0,bool mipChain=false)
    {
        var texture = new Texture2D(w,h,TextureFormat.RGBA32,mipChain) { wrapMode=TextureWrapMode.Clamp };
        texture.SetPixels32(colors);
        texture.Apply(mipChain,true);
        return Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*.5f,100,0,
            SpriteMeshType.FullRect,Vector4.one*border);
    }

    static Sprite Draw(int w,int h,System.Func<float,float,Color> pixel,int border=0,bool mipChain=false)
    {
        var colors = new Color32[w*h];
        for (int y=0;y<h;y++)
            for (int x=0;x<w;x++) colors[y*w+x] = pixel(x+.5f,y+.5f);
        return BuildSprite(w,h,colors,border,mipChain);
    }

    // Each pip is on a 3 by 3 grid, indexed from the lower left.
    static readonly int[] Masks = {0,16,68,84,325,341,365};

    static readonly Color[] Base = {
        Ivory, new Color32(60,226,210,255), new Color32(255,116,75,255),
        new Color32(205,154,255,255), new Color32(35,49,86,255),
        new Color32(11,97,72,255), new Color32(165,18,57,255),
        new Color32(255,196,54,255), new Color32(244,114,134,255),
        new Color32(112,54,32,255), new Color32(28,33,42,255),
        new Color32(24,78,178,255), new Color32(14,132,86,255),
        new Color32(226,178,58,255)
    };
    static readonly Color[] Trim = {
        new Color32(177,130,62,255), new Color32(11,101,116,255),
        new Color32(162,57,32,255), new Color32(115,55,166,255),
        new Color32(255,206,101,255), new Color32(164,251,194,255), new Color32(255,193,134,255),
        new Color32(174,82,22,255), new Color32(255,232,224,255),
        new Color32(218,162,84,255), new Color32(248,198,82,255),
        new Color32(198,228,255,255), new Color32(255,212,102,255),
        new Color32(94,54,14,255)
    };

    // 16 x 16 cells, bottom row first. Each cell contains a back crest and a pip.
    // Bundled from Flagpedia https://flagcdn.com/w80.zip (no runtime network access).
    Color32[] countryPips;

    void StampFlag(Color32[] pixels,int theme,int cx,int cy,bool crest)
    {
        if(countryPips==null){
            var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var data=Resources.Load<TextAsset>("CountryPips");
            if(!data || !atlas.LoadImage(data.bytes) || atlas.width!=1280 || atlas.height!=1280){
                Object.Destroy(atlas);
                throw new System.InvalidOperationException("CountryPips atlas is missing or invalid.");
            }
            countryPips=atlas.GetPixels32();
            Object.Destroy(atlas);
        }
        int index=theme-FirstFlag;
        int width=crest?80:28, height=crest?56:20;
        int src=(index/16*80+(crest?0:56))*1280+index%16*80;
        int dst=(cy-height/2)*128+cx-width/2;
        for(int row=-2;row<height+2;row++){
            int start=dst+row*128;
            for(int col=-2;col<width+2;col++)
                pixels[start+col]=crest?Trim[4]:Ink;
            if(row>=0 && row<height)
                System.Array.Copy(countryPips,src+row*1280,pixels,start,width);
        }
    }
    // One design per set. Hidden tiles never need values or a hand index.
    readonly Sprite[] backs = new Sprite[Titles.Length];
    public Sprite Back(int theme)
    {
        theme=Mathf.Clamp(theme,0,Titles.Length-1);
        if (backs[theme]) return backs[theme];
        int finish=theme>=FirstFlag?4:theme;
        Color trim=Trim[finish], body=Base[finish];
        Color bodyDark52=Color.Lerp(body,Ink,.52f), bodyDark58=Color.Lerp(body,Ink,.58f);
        int crestFreq=4+2*(theme%4);
        var colors=new Color32[128*256];
        for (int y=0;y<256;y++)
        {
            float fy=y+.5f;
            float v=Mathf.Abs(fy-128f);
            float edgeY=128f-v;
            Color rowColor=Color.Lerp(body,Ink,.10f+.22f*(1f-fy/256f));
            int rowOffset=y*128;
            for (int x=0;x<128;x++)
            {
                float fx=x+.5f;
                float u=Mathf.Abs(fx-64f);
                float edge=Mathf.Min(64f-u,edgeY);
                float radius=Mathf.Sqrt(u*u+v*v);
                float angle=Mathf.Atan2(v,u);
                Color c=rowColor;
                float line;
                switch(theme)
                {
                    case 0: line=u+v; break;                              // Ivory lattice
                    case 1: line=v+9f*Mathf.Cos(u*.087f); break;          // Lagoon waves
                    case 2: line=v-u*.8f; break;                          // Ember chevrons
                    case 3: line=radius+7f*Mathf.Cos(6f*angle); break;    // Orchid petals
                    case 4: line=radius; break;                           // Midnight rings
                    case 5: line=Mathf.Max(u,v*.54f); break;              // Jade frames
                    case 6: line=u-v*.55f; break;                         // Crimson facets
                    case 7: line=angle*28f+radius*.35f; break;            // Mango sunburst
                    case 8: line=u+10f*Mathf.Sin(v*.075f); break;         // Coral ripples
                    case 9: line=u+6f*Mathf.Sin(v*.045f)+v*.12f; break;   // Mahogany grain
                    case 10: line=Mathf.Abs(u-v*.62f); break;             // Obsidian shards
                    case 11: line=Mathf.Max(u+v*.35f,v*.72f); break;      // Sapphire prism
                    case 12: line=radius+5f*Mathf.Cos(8f*angle); break;   // Emerald rosette
                    default: line=Mathf.Min(u,v)+radius*.28f; break;      // Royal Gold filigree
                }
                if(Mathf.Repeat(line,22f)<4f)c=Color.Lerp(c,trim,.54f);
                float diamond=u+v*.61f;
                if(diamond<48f)c=diamond>43f?trim:bodyDark52;
                float crest=20f+8f*Mathf.Cos(crestFreq*angle);
                if(radius<crest)c=trim;
                if(u+v*.66f<9f)c=body;
                if(u+Mathf.Abs(v-95f)<10f)c=trim;
                if(edge<13f)c=edge<4f?bodyDark58:edge<9f?trim:body;
                colors[rowOffset+x]=Rounded(c,fx,fy,128,256,14f);
            }
        }
        if(theme>=FirstFlag)StampFlag(colors,theme,64,128,true);
        var back=BuildSprite(128,256,colors,0,false);
        back.name=Titles[theme]+" back";
        return backs[theme]=back;
    }

    public Sprite Face(int top,int bottom,int theme)
    {
        theme=Mathf.Clamp(theme,0,Titles.Length-1);
        if (faces[theme,top,bottom]) return faces[theme,top,bottom];
        int finish=theme>=FirstFlag?0:theme;
        Color trim = Trim[finish];
        Color baseCol = Base[finish];
        Color baseDark = baseCol*.83f;
        Color pip = (theme==4 || theme==10 || theme==12) ? trim
            : (theme<=3 || theme==7 || theme==13) ? Ink : Ivory;
        var colors = new Color32[128*256];
        for (int y=0;y<256;y++)
        {
            float fy=y+.5f;
            float dy=fy-128f;
            float absDy=Mathf.Abs(dy);
            float edgeY=128f-absDy;
            Color rowBase=Color.Lerp(baseDark,baseCol,.25f+.75f*fy/256f);
            int halfMask=Masks[fy>128f ? top : bottom];
            float yMod128=fy%128f;
            int row=(int)(yMod128/42.67f);
            int rowOffset=y*128;
            for (int x=0;x<128;x++)
            {
                float fx=x+.5f;
                float dx=fx-64f;
                float absDx=Mathf.Abs(dx);
                float edge = Mathf.Min(64f-absDx,edgeY);
                Color c = rowBase;
                // Fine engraving behind the pips and a distinct center stud per finish.
                float mark = dx*dx+dy*dy;
                switch (theme)
                {
                    case 1:
                        if ((fy+4f*Mathf.Sin(fx*.10f))%19f<2f) c=Color.Lerp(c,Color.white,.22f);
                        break;
                    case 2:
                        if ((fy+absDx*.6f)%26f<4f) c=Color.Lerp(c,trim,.18f);
                        mark = absDx*6f+absDy*6f;
                        break;
                    case 3:
                        if ((fy+fx)%32f<2f || (fy-fx+128f)%32f<2f) c=Color.Lerp(c,Color.white,.22f);
                        mark = Mathf.Max(absDx,absDy)*8f;
                        break;
                    case 5:
                        float vein=fy+.65f*fx+7f*Mathf.Sin(fy*.083f+fx*.044f);
                        c=Color.Lerp(c,trim,.19f*Mathf.Pow(Mathf.Abs(Mathf.Sin(vein*.064f)),7f));
                        if (edge<3f) c=trim;
                        break;
                    case 6:
                        if ((fx+fy)%38f<2f || (256f+fy-fx)%38f<2f) c=Color.Lerp(c,trim,.16f);
                        if (edge<4f || (edge>7f && edge<9f)) c=trim;
                        mark=(absDx+absDy)*5f;
                        break;
                    case 4:
                        if (edge<3f || (edge>6f && edge<8f)) c=trim;
                        break;
                    case 7:
                        if ((Mathf.Sqrt(dx*dx+dy*dy)+5f*Mathf.Sin(fx*.09f))%24f<2.5f) c=Color.Lerp(c,Color.white,.18f);
                        break;
                    case 8:
                        if ((fy+5f*Mathf.Cos(dx*.11f))%22f<2f) c=Color.Lerp(c,trim,.22f);
                        break;
                    case 9:
                        float grain=fx+9f*Mathf.Sin(fy*.035f+fx*.02f);
                        c=Color.Lerp(c,Ink,.16f*Mathf.Pow(Mathf.Abs(Mathf.Sin(grain*.11f)),5f));
                        if (edge<3f) c=trim;
                        break;
                    case 10:
                        if ((fx+fy*.6f)%40f<2f) c=Color.Lerp(c,trim,.14f);
                        if (edge<3f || (edge>6f && edge<8f)) c=trim;
                        mark=Mathf.Max(absDx,absDy)*7f;
                        break;
                    case 11:
                        if ((fx+fy)%36f<2f || (256f+fy-fx)%36f<2f) c=Color.Lerp(c,trim,.16f);
                        if (edge<3f) c=trim;
                        mark=(absDx+absDy)*5f;
                        break;
                    case 12:
                        float emVein=fy-.55f*fx+8f*Mathf.Sin(fy*.075f-fx*.04f);
                        c=Color.Lerp(c,trim,.18f*Mathf.Pow(Mathf.Abs(Mathf.Sin(emVein*.06f)),7f));
                        if (edge<3f || (edge>6f && edge<8f)) c=trim;
                        mark=(absDx+absDy)*5f;
                        break;
                    case 13:
                        if ((absDx+fy*.7f)%28f<2f) c=Color.Lerp(c,Color.white,.22f);
                        if (edge<4f || (edge>7f && edge<9f)) c=trim;
                        mark=Mathf.Max(absDx,absDy)*7f;
                        break;
                }
                if (fy<6f) c=Color.Lerp(c,trim,.75f);
                if (absDy<1.7f && absDx<54f || mark<48f) c=trim;
                int col=(int)(fx/42.67f);
                if (theme<FirstFlag && (halfMask & (1<<(row*3+col)))!=0)
                {
                    float pdx=fx-(28+36*col);
                    float pdy=yMod128-(28+36*row);
                    float rSq=pdx*pdx+pdy*pdy;
                    if (rSq<169f) c=rSq>132.25f ? Color.Lerp(pip,c,.55f) : pip;
                }
                colors[rowOffset+x]=Rounded(c,fx,fy,128,256,14f);
            }
        }
        if(theme>=FirstFlag){
            for(int half=0;half<2;half++){
                int mask=Masks[half==0?bottom:top];
                for(int cell=0;cell<9;cell++)
                    if((mask & (1<<cell))!=0)
                        StampFlag(colors,theme,28+36*(cell%3),128*half+28+36*(cell/3),false);
            }
        }
        var face = BuildSprite(128,256,colors,0,false);
        face.name = Titles[theme]+" "+top+"-"+bottom;
        return faces[theme,top,bottom] = face;
    }

    static void Release(Sprite s)
    {
        if (!s) return;
        Object.Destroy(s.texture);
        Object.Destroy(s);
    }

    public void Dispose()
    {
        foreach (var s in faces) Release(s);
        foreach (var s in backs) Release(s);
        Release(Panel);
        Release(Glow);
        Release(Felt);
    }
}
