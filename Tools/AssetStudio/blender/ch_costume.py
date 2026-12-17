"""CH-02–06 • Astral Fracture. Yerleşik atlasları kullanan, kemiklere bağlı kalıp parçaları."""
import math
from math import sin, cos, pi, exp
import bpy
import bmesh
import numpy as np
from mathutils import Vector

# Metal, sırça ve bez için her kahramanın kendi BaseColor atlasında ton örnekleri.
# Ek parçalar, ortak 4x4 dokuma örneğini tekrarlar. Yeni bir malzeme yuvası açılmaz.
TONES = dict(steel=(.115,.09,.17), dark=(.032,.022,.056), gold=(.52,.31,.14),
             bone=(.68,.57,.63), wine=(.26,.035,.075), light=(.31,.08,.65), ink=(.016,.009,.029))
HEAD, CHEST, HIP = "Head", "Spine2", "Hips"


class Pattern:
    def __init__(self, rig, objects):
        self.rig = rig
        self.mats = {m.name.split("_")[-1]: m for o in objects for m in o.data.materials}
        self.faces, self.points, self.bones, self.paint = [], [], [], []
        self.samples, self.pixels = {}, {}

    def swatch(self, tone):
        if tone in self.samples:
            return self.samples[tone]
        mat = self.mats.get("Astral") if tone == "light" else None
        mat = mat or self.mats["Main"]
        if mat.name not in self.pixels:
            im = next(n.image for n in mat.node_tree.nodes if n.type == "TEX_IMAGE" and n.image
                      and "BaseColor" in n.image.filepath)
            w, h = im.size
            a = np.empty(w*h*4, np.float32)
            im.pixels.foreach_get(a)
            self.pixels[mat.name] = a.reshape(h,w,4)[:,:,:3]
        a = self.pixels[mat.name]
        h,w,_ = a.shape
        rgb = a[4:-4:4,4:-4:4]
        loss = np.linalg.norm(rgb - TONES[tone],axis=2)
        for dy,dx in ((2,2),(-2,2),(2,-2),(-2,-2)):
            loss += np.linalg.norm(rgb-a[4+dy:h-4+dy:4,4+dx:w-4+dx:4],axis=2)*.55
        y,x = np.unravel_index(loss.argmin(),loss.shape)
        self.samples[tone] = (mat, (4*x+4.5)/w, (4*y+4.5)/h, 1.8/w)
        return self.samples[tone]

    def loft(self, rings, bone, tone, trim=None):
        first = len(self.points)
        n = len(rings[0])
        for i, ring in enumerate(rings):
            mark = len(self.points)
            self.points.extend(ring)
            self.bones.extend([bone]*n)
            if i:
                for j in range(n):
                    a,b = mark+j, mark+(j+1)%n
                    self.faces.append((a-n,b-n,b,a))
                    self.paint.append(trim if trim and j == 0 else tone)
        for start,d in ((first,-1),(mark,1)):
            self.faces.append([start+i for i in range(n)][::d])
            self.paint.append(tone)

    def cord(self, pts, r, tone, bone=CHEST, n=8, flatten=1):
        p = list(map(Vector,pts))
        axis = None
        rings = []
        for i, c in enumerate(p):
            t = (p[min(len(p)-1,i+1)] - p[max(0,i-1)]).normalized()
            if axis is None:
                axis = Vector((0,1,0)) if abs(t.y)<.93 else Vector((0,0,1))
            u = t.cross(axis).normalized()
            axis = u.cross(t).normalized()
            size = r[i] if isinstance(r,list) else r
            rings.append([c+size*(u*cos(j*2*pi/n)+axis*flatten*sin(j*2*pi/n)) for j in range(n)])
        self.loft(rings,bone,tone)

    def arc(self, c, r, start, end, width, tone, bone=CHEST, tilt=0):
        span = max(6,int(abs(end-start)/6))
        self.cord([(c[0]+r*cos(a), c[1]+r*tilt*sin(a), c[2]+r*sin(a))
                   for a in np.linspace(math.radians(start),math.radians(end),span+1)],width,tone,bone)

    def blade(self, line, width, tone, bone=CHEST, trim="gold", axis=(1,0,0), depth=.014):
        # Altı yüzlü yüksek sırt ve iki eğimli omuz. Her iki uçta ince kapak.
        p = list(map(Vector,line))
        rings = []
        for i,c in enumerate(p):
            t = (p[min(i+1,len(p)-1)]-p[max(i-1,0)]).normalized()
            n = t.cross(Vector(axis)).normalized()
            u = n.cross(t).normalized()
            w = width[i] if isinstance(width,list) else width
            a = u*w
            b = n*min(depth,w*.72)
            rings.append([c-a,c-.80*a+.45*b,c+1.45*b,c+.80*a+.45*b,c+a,c+.86*a-.32*b,c-.86*a-.32*b])
        self.loft(rings,bone,tone,trim)

    def mantle(self, side, layers, width, tone, trim="gold", rise=0, bone=None):
        s = side
        bone = bone or ("LeftShoulder" if s>0 else "RightShoulder")
        for i in range(layers):
            x = .135 + i*.038
            z = 1.55 - i*.046 + rise
            self.blade([(s*x,.026,z+.03),(s*(x+.05),-.026,z+.044),
                        (s*(x+width*.72),-.052,z+.01),(s*(x+width),-.056,z-.044-i*.025)],
                       [.034,.105,.093,.003],tone,bone,trim,(0,1,0),.034)
            self.cord([(s*x,-.055,z+.022),(s*(x+.05),-.134,z+.048),
                       (s*(x+width*.72),-.147,z+.012),(s*(x+width),-.061,z-.044-i*.025)],
                      [.003,.006,.005,.0015],trim,bone,6)

    def seal(self, c, r, tone="gold", bone=CHEST, split=False):
        self.arc(c,r,10 if split else 0,163 if split else 359,r*.072,tone,bone)
        if split:
            self.arc((c[0]+.017,c[1],c[2]-.02),r,182,338,r*.067,"light",bone)
        x,y,z = c
        for i in range(4):
            a = i*pi/2
            self.blade([(x+f*r*cos(a),y-.006,z+f*r*sin(a)) for f in (.28,.84,1.46)],
                       [r*.04,r*.18,r*.012],tone,bone,None,(-sin(a),0,cos(a)),r*.08)

    def finish(self, name):
        if not self.points:
            return
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.points,[],self.faces)
        uv = me.uv_layers.new(name="UVMap")
        slots = {}
        for f,tone in zip(me.polygons,self.paint):
            mat,x,y,r = self.swatch(tone)
            if mat.name not in slots:
                slots[mat.name] = len(me.materials)
                me.materials.append(mat)
            f.material_index = slots[mat.name]
            for j,k in enumerate(f.loop_indices):
                a = (j+.5)*2*pi/len(f.loop_indices)
                uv.data[k].uv = x+cos(a)*r,y+sin(a)*r
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        me.update()
        ob = bpy.data.objects.new(name,me)
        bpy.context.scene.collection.objects.link(ob)
        ob.parent = self.rig
        ob.modifiers.new("Armature","ARMATURE").object = self.rig
        for bone in sorted(set(self.bones)):
            key = "mixamorig:" + bone
            assert key in self.rig.data.bones, key
            ob.vertex_groups.new(name=key).add([i for i,b in enumerate(self.bones) if b == bone],1,"REPLACE")
        self.points, self.faces, self.bones, self.paint = [], [], [], []
        return ob


def morph(ob, fn):
    for vert in ob.data.vertices:
        vert.co = fn(*vert.co)
    ob.data.update()


# Şakak, çene köşesi, kaş hattı, burun, dudak ve elmacık kemiği. Metre cinsinden.
FACE = {
    "ayaz": (1.04,.135,-.003,.004,.000,.004),
    "ebe": (.97,.077,-.004,.007,-.004,-.003),
    "elyra": (1.01,-.048,.003,-.001,.004,.004),
    "lilith": (.94,-.072,.006,.003,-.002,.006),
    "ozan": (1.025,.093,.001,.003,.003,.002),
    "silahtar": (1.09,.19,-.005,.006,-.002,.002),
    "heroine": (.98,.04,.002,.002,-.001,.005),
    "esik": (1,.025,-.001,.001,0,.002)
}


def portrait(k, objects):
    a,j,b,n,m,g = FACE[k]
    def face(x,y,z):
        w = min(1,max(0,(-y+.026)*13))
        e = abs(x)
        bell = lambda t,s: exp(-((z-t)/s)**2)
        f = exp(-((e-.032)/.022)**2)
        lip = exp(-((e-.016)/.013)**2)*bell(1.679,.012)
        # Alt çeneyi boyna yaklaştır, dudakları ve boyun dikişini sabit tut.
        under = bell(1.617,.034)*exp(-(e/.057)**2)*min(1,max(0,(-y-.018)*19))
        return (x*(1+w*((a-1)*bell(1.733,.076)+j*bell(1.682,.03))+.16*under),
                y-w*(g*f*bell(1.72,.021)+n*exp(-(x/.014)**2)*bell(1.707,.021))+.009*under,
                z+w*(b*bell(1.745,.014)*f*(x*0.5+1)+m*lip)+(.013 if k=="silahtar" else .024)*under)
    morph(objects.get("Head") or objects["HR_Head"],face)
    hair = objects.get("Hair") or objects.get("HR_Hair")
    if k in ("ayaz","ozan","silahtar","ebe","elyra","lilith"):
        lean,high,fall = dict(ayaz=(-.018,.008,.045),ozan=(.027,.013,.035),
                              silahtar=(-.02,-.004,.012),ebe=(.014,.01,.027),
                              elyra=(.026,.014,.012),lilith=(-.015,.009,.02))[k]
        def cut(x,y,z):
            top = max(0,min(1,(z-1.80)/.067))
            fringe = max(0,min(1,(1.803-z)/.10))*min(1,abs(x)*14)
            return (x+lean*top**2 + .07*x*fringe,y+top*(.025 if k=="ayaz" else -.009),
                    z+high*top-fall*fringe*(1 if x>0 else .38))
        morph(hair,cut)


def town(p,k,obs):
    portrait(k,obs)
    if k == "ayaz":
        p.mantle(-1,2,.146,"steel","bone")
        for i in range(3):
            p.cord([(-.152,-.087,1.52-i*.036),(-.095,-.158,1.49-i*.039),
                    (.026,-.19,1.484-i*.042),(.147,-.104,1.55-i*.03)],
                   [.009,.023,.022,.007],"bone" if i==0 else "steel",n=10,flatten=.43)
        p.seal((.093,-.167,1.478),.037)
        p.blade([(-.054,-.13,1.257),(-.1,-.173,1.13),(-.114,-.222,.89),(-.183,-.277,.57)],
                [.038,.044,.049,.012],"steel",HIP,"bone")
    elif k == "ebe":
        for s in (-1,1):
            p.blade([(s*.05,-.105,1.577),(s*.122,-.152,1.492),(s*.09,-.183,1.35),(s*.04,-.155,1.226)],
                    [.024,.056,.042,.008],"wine",CHEST)
            for i in range(3):
                p.cord([(s*.117,-.144,1.20),(s*(.122+i*.019),-.225,.83),
                        (s*(.125+i*.032),-.284,.38)],.0045,"gold" if i==0 else "wine",HIP,5)
        p.seal((0,-.189,1.405),.042)
    elif k == "silahtar":
        p.mantle(-1,3,.153,"steel","gold")
        for i in range(3):
            p.blade([(-.143,-.139,1.26-i*.074),(-.106,-.16,1.213-i*.074),(-.045,-.18,1.212-i*.074)],
                    [.031,.035,.012],"dark",HIP,"gold",(0,0,1))
        for s in (-1,1):
            p.cord([(s*.062,-.064,1.713),(s*.046,-.113,1.663),(s*.02,-.126,1.639),(0,-.116,1.628)],
                   [.005,.016,.021,.017],"dark",HEAD,9)
        p.cord([(-.157,-.082,1.541),(-.09,-.173,1.452),(.09,-.166,1.299),(.138,-.103,1.237)],
               .031,"dark",CHEST,8,.32)
        p.seal((-.055,-.184,1.42),.031)
    elif k == "ozan":
        for i in range(3):
            p.cord([(-.151,-.091,1.501-i*.031),(-.034,-.182,1.474-i*.032),(.137,-.125,1.541-i*.025)],
                   [.01,.021,.012],"wine" if i==1 else "gold",CHEST,9,.4)
        for i in range(3):
            p.blade([(-.08,-.124,1.25),(-.161,-.151,1.03),(-.18-i*.045,-.184,.74),(-.224-i*.051,-.192,.49+i*.086)],
                    [.022,.038,.041,.009],("gold","wine","steel")[i],HIP,"bone")
        p.cord([(-.065,-.073,1.82),(-.105,-.021,1.89),(-.117,.062,1.872)],
               [.016,.033,.005],"wine",HEAD)
    elif k=="elyra":
        morph(obs["Earrings"],lambda x,y,z:(x*.93,y,z+.035))
        for s in (-1,1):
            p.cord([(s*.048,-.042,1.724),(s*.06,-.045,1.714),(s*.061,-.045,1.708)],
                   [.003,.005,.003],"gold",HEAD,8)
        p.mantle(1,1,.124,"steel")
        p.seal((.11,-.169,1.486),.046)
        for i in range(2):
            p.cord([(.124,-.108,1.192),(.144,-.15,1.094-i*.041),(.2,-.084,1.058-i*.046),
                    (.182,.042,1.183)],.005,"gold",HIP,6)
    elif k=="lilith":
        for s in (-1,1):
            p.blade([(s*.065,-.055,1.626),(s*.079,-.116,1.55),(s*.06,-.176,1.471),(0,-.192,1.402)],
                    [.016,.031,.023,.002],"dark",CHEST,"wine")
            p.cord([(s*.066,-.091,1.712),(s*.085,-.097,1.684),(s*.089,-.108,1.638)],
                   [.003,.008,.001],"light",HEAD,6)


def edge(p, obs, form, tier, family, stage, second):
    portrait("esik", obs)
    if "Demon_Sash" in obs:
        morph(obs["Demon_Sash"], lambda x,y,z:(x*(1+.4*max(0,1.14-z)),y,z-.09*max(0,1.15-z)))
    if form=="human":
        for s in (-1,1):
            for i in range(2):
                p.cord([(s*.045,-.096,1.841+i*.013),(s*.068,-.109,1.85+i*.013),
                        (s*.09,-.087,1.863+i*.013),(s*.079,-.058,1.863+i*.013)],
                       .007,"bone",HEAD,7)
        p.seal((0,-.188,1.497),.038)
        p.blade([(0,-.141,1.248),(0,-.177,1.11),(0,-.206,.86),(0,-.274,.515)],
                [.046,.074,.081,.004],"bone",HIP)
    elif form=="demon":
        for s in (-1,1):
            for i in range(3):
                p.blade([(s*(.139+i*.005),-.049+i*.069,1.156),(s*(.211+i*.007),-.107+i*.102,.966),
                         (s*(.24+i*.039),-.156+i*.126,.722),(s*(.32+i*.059),-.196+i*.145,.362+i*.11)],
                        [.016,.069,.062,.002],"dark" if i!=1 else "wine",HIP,"steel")
    else:
        p.seal((0,.149,1.428),.055)
    if form=="human" and tier in (1,2,3):
        for s in (-1,1):
            p.blade([(s*.046,-.124,1.526),(s*.142,-.138,1.568),(s*.233,-.087,1.62)],
                    [.008,.033,.001],"bone",CHEST,"gold",(0,0,1))
    if tier in (2,3):
        for s in (-1,1):
            p.blade([(s*.123,-.108,1.15),(s*.193,-.159,.939),(s*.268,-.184,.645),
                     (s*(.34+.1*(tier-2)),-.165,.328+.135*(tier-2))],
                    [.026,.065,.043,.002],"bone" if form=="human" else "steel",HIP,
                    "gold" if form=="human" else "light")
        for key,o in obs.items():
            if any(t in key for t in ("Skirt","Drape","Tabard","Sash","Seams_T2","Seams_T3")):
                morph(o,lambda x,y,z:(x*(1+max(0,1.17-z)*.21*(tier-1)),y*(1+.08*(tier-1)),z))
    if tier==3:
        for s in (-1,1):
            p.blade([(s*.151,.108,1.064),(s*.226,.183,.932),(s*.35,.319,.781),(s*.493,.349,.893)],
                    [.022,.041,.026,.002],"steel",HIP,"light" if form!="human" else "bone")
    if stage==3:
        for s in (-1,1):
            p.cord([(s*.055,-.02,1.83),(s*.142,.015,1.93),(s*.177,.046,2.01),
                    (s*.146,.052,2.128),(s*.047,.026,2.187)],
                   [.038,.042,.036,.025,.002],"steel",HEAD,10)
        p.seal((0,-.19,1.413),.055,"light",split=True)
    for f,level in ((family,stage),(second,.5)):
        if not f:
            continue
        if f=="shell":
            for s in ((-1,1) if level>1 else (-1,)):
                p.mantle(s,1+int(level),.13+.023*level,"bone","steel",.027)
                if level>=1:
                    for j in range(int(level)+1):
                        z = 1.54-j*.062
                        p.blade([(s*.159,-.109,z),(s*.111,-.182,z-.018),(s*.045,-.199,z-.064),(0,-.203,z-.13)],
                                [.026,.045,.038,.002],"bone",CHEST,"steel",(0,0,1),.024)
        elif f=="claw":
            length = {.5:.15,1:.30,2:.45,3:.6}[level]
            # Sağ eldeki silah korunur. Enerji uzantısı elin dışından akar.
            p.cord([(-.388,-.031,1.287),(-.466,-.095,1.246),(-.54,-.217,1.158)],
                   [.059,.084,.053],"dark","RightForeArm",10)
            for r in range(3):
                p.blade([(-.402-r*.042,-.063-r*.067,1.326-r*.037),
                         (-.493-r*.043,-.117-r*.062,1.285-r*.043),
                         (-.576-r*.043,-.164-r*.053,1.235-r*.047)],
                        [.018,.036,.002],"steel","RightForeArm","light",(0,1,0))
            for j in range(-2,3):
                x = -.564+j*.023
                reach = length*(1-.109*abs(j))
                p.cord([(x,-.248,1.147),(x+j*.014,-.332,1.091),
                        (x-.073+j*.025,-.367-reach*.26,1.047-reach*.145),
                        (x-.122+j*.044,-.374-reach*.6,1.047-reach*.286),
                        (x-.086+j*.039,-.381-reach*.85,1.052-reach*.303),
                        (x-.008+j*.03,-.397-reach*.96,1.078-reach*.268)],
                       [.022,.024,.019,.015,.01,.0016],"light" if j in (-1,1) else "steel","RightHand",8)
        elif f=="void":
            for s in ((1,-1) if level>1 else (1,)):
                for i in range(1+int(level)):
                    p.blade([(s*(.09-i*.027),-.135,1.559),(s*(.139-i*.035),-.175,1.502),
                             (s*(.134-i*.041),-.174,1.413),(s*(.09-i*.036),-.165,1.292-i*.036)],
                            [.009,.042,.029,.003],"ink",CHEST,"light")
            if level>=1:
                for k in ("Drape_L","Demon_Scales","Demon_Sash"):
                    if k in obs:
                        morph(obs[k],lambda x,y,z:(x*.85,y*.92,z+.14*level*max(0,1.135-z)))


def enemy(p,k,obs):
    if k in ("stitcher","skirmisher","imp","shoveler"):
        for s,side in ((1,"Left"),(-1,"Right")):
            name = side+"Leg"
            v = p.rig.data.bones["mixamorig:"+name].head_local
            w = p.rig.data.bones["mixamorig:"+side+"Foot"].head_local
            r = dict(stitcher=.047,skirmisher=.04,imp=.048,shoveler=.086)[k]
            p.cord([v.lerp(w,f) for f in (.03,.17,.46,.81,.94)],
                   [r,r*1.18,r*1.03,r*.63,r*.74],"steel",name,9)
            p.cord([v.lerp(w,f) for f in (.165,.219)],r*1.21,"gold" if k=="stitcher" else "dark",name,9)
            p.blade([v.lerp(w,f)+Vector((s*r*.24,-r*1.08,0)) for f in (-.12,.142,.55,.849)],
                    [.006,r*.69,r*.41,.002],"steel",name,"light" if k=="skirmisher" else "dark")
    if k=="bell":
        for s in (-1,1):
            p.blade([(s*.063,-.178,1.46),(s*.125,-.22,1.18),(s*.146,-.284,.731),
                     (s*.175,-.396,.233)], [.017,.047,.052,.007],"bone",CHEST,"wine")
            p.blade([(s*.082,.038,1.48),(s*.185,.059,1.578),(s*.252,.055,1.736),(s*.246,.026,1.809)],
                    [.015,.054,.043,.002],"wine",CHEST,"gold")
            p.arc((0,.084,1.753),.299,192 if s<0 else 285,255 if s<0 else 348,.014,"light")
            p.blade([(s*.106,-.127,1.204),(s*.157,-.176,.99),(s*.191,-.276,.534),(s*.232,-.314,.17)],
                    [.023,.053,.072,.003],"wine",HIP,"steel")
    if k=="warlock":
        for s in (-1,1):
            p.arc((0,.025,1.792),.189,96 if s<0 else -78,233 if s<0 else 55,.013,"steel",HEAD)
            for j in range(2):
                p.blade([(s*.031,-.131,1.541),(s*.064,-.173,1.412),(s*.085,-.168,1.24),
                         (s*(.093+.079*j),-.226,.79),(s*(.105+.114*j),-.337,.243+.193*j)],
                        [.026,.042,.028,.061,.004],"bone" if not j else "wine",CHEST,"gold")
    if k=="stitcher":
        p.blade([(-.113,-.139,1.544),(.047,-.203,1.413),(.093,-.153,1.241),(.136,-.182,.989),(.236,-.18,.631)],
                [.026,.064,.033,.06,.002],"wine",CHEST,"gold")
        for i in range(3):
            p.cord([(.092,-.128,1.20),(.184,-.185,1.09),(.262,-.192,.887-.119*i),
                    (.318,-.075,.958-.081*i),(.204,.083,1.165)],.009,"gold" if i==0 else "steel",HIP,6)
        p.mantle(1,2,.137,"wine")
        for i in range(3):
            p.cord([(-.156+i*.069,-.139,1.21),(-.146+i*.069,-.174,1.167)],.016,"light",HIP)
    if k=="skirmisher":
        for j in range(3):
            p.blade([(-.15,-.113,1.513-j*.049),(0,-.189,1.465-j*.059),(.113,-.128,1.459-j*.075)],
                    [.003,.031,.004],"steel",CHEST,"light",(0,0,1))
        for s in (-1,1):
            p.cord([(s*.056,-.065,1.796),(s*.121,.021,1.848),(s*.16,.151,1.879),(s*.199,.249,1.868)],
                   [.029,.037,.021,.002],"steel",HEAD,7)
            for i in range(2):
                p.blade([(s*.147,.062,1.43),(s*.211,.172,1.408),(s*(.247+i*.076),.427,1.32-i*.161)],
                        [.013,.056,.001],"dark",CHEST,"light")
    if k=="shoveler":
        for j in range(3):
            p.blade([(-.165,-.183,1.501-j*.13),(0,-.25,1.446-j*.117),(.165,-.183,1.501-j*.13)],
                    [.036,.074,.036],"steel",CHEST,"dark",(0,0,1),.044)
        for s in (-1,1):
            p.mantle(s,3,.171,"steel","dark",.073)
            for i in range(2):
                x = s*(.334+i*.06)
                p.cord([(x,-.018-i*.072,1.328-i*.065),(x+s*.056,-.035-i*.069,1.267-i*.053),
                        (x+s*.085,-.094-i*.079,1.202-i*.042)],
                       [.083,.114,.084],"steel","LeftForeArm" if s>0 else "RightForeArm",8)
            p.blade([(s*.153,.074,1.476),(s*.107,.156,1.352),(s*.04,.152,1.214)],
                    [.008,.039,.002],"light",CHEST,"dark")
    if k=="imp":
        morph(obs["Imp_Shell"],lambda x,y,z:(x*1.19,y*1.19,z))
        for s in (-1,1):
            p.cord([(s*.046,0,1.77),(s*.156,-.006,1.85),(s*.16,-.065,1.945),(s*.103,-.113,1.979)],
                   [.049,.048,.031,.002],"steel",HEAD)
        p.seal((0,-.293,1.26),.109,"light")
    if k=="mainspring":
        p.mantle(-1,3,.164,"steel","gold",.02)
        p.cord([(-.139,-.092,1.514),(-.108,-.17,1.461),(.079,-.175,1.219)],
               [.042,.051,.029],"wine",CHEST,9,.35)
    if k=="lockface":
        for s in (-1,1):
            p.blade([(s*.06,-.114,1.546),(s*.138,-.147,1.491),(s*.112,-.175,1.182),
                     (s*.175,-.237,.769),(s*.21,-.286,.405)],
                    [.014,.051,.029,.065,.003],"bone",CHEST,"gold")
    if k=="marksman":
        p.blade([(-.078,-.055,1.754),(-.093,.034,1.765),(-.109,.189,1.73),(-.123,.307,1.64)],
                [.018,.037,.031,.002],"wine",HEAD,"gold",(0,0,1))
        for s in (-1,1):
            p.cord([(s*.038,-.142,1.746),(s*.081,-.133,1.749),(s*.108,-.076,1.751)],.007,"gold",HEAD)
    if k=="anvil":
        for i in range(3):
            p.arc((0,-.237,1.326),.064+i*.033,205,491,.01,"light" if i==0 else "steel")
        for s in (-1,1):
            p.blade([(s*.062,-.157,1.132),(s*.115,-.215,.957),(s*.181,-.25,.67)],
                    [.067,.076,.016],"wine",HIP)
    if k=="dummy":
        for i in range(3):
            p.arc((0,-.209,1.425),.057+i*.049,0,359,.015,"bone" if i%2==0 else "wine")
        p.cord([(0,-.197,1.41),(0,-.222,1.41)],.036,"gold")
        for s in (-1,1):
            p.mantle(s,1,.127,"bone","dark")
            p.cord([(s*.131,-.113,1.529),(-s*.12,-.144,1.18)],.022,"wine",CHEST,8,.52)


def insignia(p, which):
    c = (0,-.141,2.313)
    x,y,z = c
    if which=="clock":
        for s in (-1,1):
            p.cord([(s*.086,y,z+.111),(-s*.088,y,z+.111),(s*.088,y,z-.111),(-s*.086,y,z-.111)],
                   .011,"light",HEAD)
    elif which=="anvil":
        p.blade([(0,y,z+.094),(0,y,z+.047),(0,y,z-.021),(0,y,z-.078),(0,y,z-.1)],
                [.146,.126,.04,.08,.088],"light",HEAD)
    elif which=="choir":
        for i in range(3):
            p.arc((x+.066*(i-1),y,z+.04*(i%2)),.061,0,357,.009,"light",HEAD)
    else:
        for i in range(3):
            p.arc(c,.04+.039*i,0,357,.009,"light",HEAD)


def plate(p,k,part,side,phase):
    # Eklem hattı boyunca kıvrılan, iki ucu kıvrık oluklu koruma. Alt ve üst parçalar
    # eklemde birleşmez. Kol ve bacak dönünce her koruma kendi kemiğini takip eder.
    bone = side+part
    target = side+{"Arm":"ForeArm","ForeArm":"Hand","UpLeg":"Leg","Leg":"Foot"}[part]
    a,b = (p.rig.data.bones["mixamorig:"+name].head_local for name in (bone,target))
    t = (b-a).normalized()
    u = t.cross(Vector((0,-1,0))).normalized()
    v = u.cross(t).normalized()
    r = {"Arm":.093,"ForeArm":.077,"UpLeg":.102,"Leg":.080}[part]
    if k in ("greatdemon","echo","anvil"):
        r *= 1.45 if part=="Arm" else 1.29
    if k=="knight":
        r *= 1.11
    if k=="commander" and side=="Right":
        r *= 1.09
    flutes = {"demonking":6,"commander":4,"keeper":12,"knight":3,"greatdemon":5,"echo":4,"anvil":4}[k]
    inner = "bone" if k=="knight" else "wine" if k=="commander" else "steel"
    rim = "gold" if k in ("knight","commander","demonking") else "light" if phase>1 else "dark"
    rings = []
    # Profilin içe kıvrılan kenarı ve omurga vurgusu
    profile = [(0,.76),(.012,.94),(.032,1),(.058,1.01),(.071,1.03),(.094,1.03),(.104,1),
               (.156,.99),(.23,.958),(.31,.94),(.42,.895),(.54,.836),(.65,.78),(.74,.753),
               (.81,.738),(.865,.747),(.897,.8),(.934,.8),(.958,.774),(.99,.73),(1,.6)]
    for h,w in profile:
        ring = []
        for j in range(48):
            angle = j*pi/24
            twist = .46*h if k in ("demonking","greatdemon") else 0
            ridge = (.5+.5*cos(flutes*(angle+twist)))**3
            front = max(0,sin(angle))**6
            d = r*w*(1+.095*ridge+.14*front)
            z = .044+h*.835 + .091*front*(h*2-1)
            ring.append(a.lerp(b,z) + d*(u*cos(angle)+v*sin(angle)))
        rings.append(ring)
    start = len(p.faces)
    p.loft(rings,bone,inner)
    for i in (4,16):
        p.paint[start+48*i:start+48*(i+1)] = [rim]*48


def boss(p,k,phase,obs):
    pieces = {
        "demonking":["Arm","ForeArm","Leg","UpLeg"], "commander":["Arm","ForeArm","Leg","UpLeg"],
        "keeper":["Arm","ForeArm","Leg","UpLeg"], "knight":["ForeArm"],
        "echo":["ForeArm","Leg"], "greatdemon":["Arm","ForeArm","Leg"],
        "anvil":["Arm","ForeArm","UpLeg","Leg"]
    }
    for part in pieces.get(k,[]):
        for side in ("Left","Right"):
            plate(p,k,part,side,phase)
    open_ = phase>1
    last = phase==3
    if k in ("demonking","commander","keeper"):
        # Eski gövde maskesi kolları ve dizleri zırhtan önce kesiyor.
        for side in ("Left","Right"):
            for segment in ("Leg","ForeArm"):
                name = side+segment
                joint = p.rig.data.bones["mixamorig:"+name]
                start = joint.head_local
                end = p.rig.data.bones["mixamorig:"+side+("Foot" if segment=="Leg" else "Hand")].head_local
                radius = .057 if segment=="Leg" else .047
                p.cord([start.lerp(end,f) for f in (-.23,-.04,.17,.52,.94,1.06)],
                       [radius*f for f in (.74,1.05,1.0,.81,.63,.51)],"dark",name,12)
                p.cord([start.lerp(end,f) for f in (-.084,0,.051,.115)],
                       [radius*f for f in (1,1.19,1.18,.96)],"steel",name,10)
                p.cord([start.lerp(end,f) for f in (.062,.083)],radius*1.15,"gold",name,10)
    if k=="heroine":
        portrait(k,obs)
        for s in (-1,1):
            p.mantle(s,3 if last else 2,.148,"bone","gold",.024)
            p.blade([(s*.077,-.124,1.529),(s*.136,-.173,1.419),(s*.049,-.163,1.237),(0,-.177,1.119)],
                    [.015,.039,.027,.003],"bone",CHEST,"gold")
            p.blade([(s*.126,-.114,1.214),(s*.21,-.071,.97),(s*.291,.066,.439),(s*.343,.154,.108)],
                    [.042,.057,.086,.004],"wine",HIP,"gold")
        p.seal((0,-.201,1.429),.084,"gold",split=open_)
        if open_:
            morph(obs["HR_Seals"],lambda x,y,z:(x*(1+.09*phase),y,z-.19*x))
        if phase==2:
            p.cord([(.429,-.166,1.338),(.485,-.227,1.321),(.526,-.282,1.274),(.563,-.344,1.193),
                    (.581,-.378,1.132)],[.034,.092,.108,.092,.031],"bone","LeftForeArm",16)
            for i in range(3):
                p.cord([(.437+i*.042,-.266-i*.05,1.368-i*.066),(.536+i*.037,-.313-i*.059,1.35-i*.066),
                        (.604+i*.027,-.251-i*.056,1.286-i*.066)],.013,"light","LeftForeArm")
        if last:
            for j in range(9):
                a = j*pi/10+pi/10
                p.blade([(r*cos(a),.124,1.73+r*sin(a)) for r in (.27,.342,.423)],
                        [.006,.024,.001],"bone",HEAD,"gold",(-sin(a),0,cos(a)))
    if k=="demonking":
        for s in (-1,1):
            p.mantle(s,3,.216+.022*phase,"steel","gold",.097)
            p.cord([(s*.061,-.069,1.739),(s*.133,-.045,1.829),(s*.16,-.017,1.922),
                    (s*(.244 if open_ else .124),0,2.037),(s*(.291 if open_ else .036),.022,2.098)],
                   [.025,.038,.031,.021,.002],"gold" if last else "steel",HEAD,10)
            p.blade([(s*.131,-.081,1.571),(s*.195,-.104,1.439),(s*.212,-.178,1.047),
                     (s*.321,-.084,.586),(s*(.579 if open_ else .426),.058,.115)],
                    [.031,.089,.059,.085,.006],"wine" if open_ else "bone",CHEST)
            for i in range(3):
                p.blade([(s*.139,-.145,1.563-i*.077),(s*.109,-.196,1.507-i*.077),(0,-.186,1.376-i*.071)],
                        [.005,.041,.004],"steel",CHEST,"light" if open_ else "gold")
        if open_:
            # Bütün boynuz tacı ikinci fazda iki yana yarılır.
            for s in (-1,1):
                for j in range(2):
                    p.arc((s*(.068+.064*int(last)),.105,1.929+s*.069),.284-.023*j,
                          7 if s>0 else 104,71 if s>0 else 172,.014 if j==0 else .006,
                          "gold" if j==0 else "light",HEAD,.2)
            morph(obs["DK_Cloak"],lambda x,y,z:(x*(1+.38*max(0,1.33-z)),y,z+.21*max(0,1.4-z)))
        if last:
            for i in range(5):
                x = (i-2)*.191
                p.blade([(x,.192,1.549),(x*1.16,.208,1.188),(x*1.36,.228,.64+.059*abs(i-2))],
                        [.017,.063,.003],"light",CHEST,"gold")
    if k=="keeper":
        morph(obs["DK_Cloak"],lambda x,y,z:(x*(.51+.38*z),y*1.1,z))
        morph(obs["SK_Dial"],lambda x,y,z:(x*1.28,y,1.76+(z-1.76)*1.28+(.27*x if open_ else 0)))
        for s in (-1,1):
            p.blade([(s*.11,-.117,1.558),(s*.196,-.087,1.399),(s*.138,-.171,1.028),(s*.058,-.251,.439)],
                    [.028,.064,.025,.004],"steel",CHEST)
            p.arc((s*.018*int(open_),.163,1.709-s*.074*int(open_)),.334,
                  12 if s>0 else 188,157 if s>0 else 348,.013,"gold",HEAD)
        for i in range(12):
            a = i*pi/6
            if open_ and i in (3,7,10):
                continue
            p.cord([(r*cos(a),.144,1.71+r*sin(a)) for r in (.311,.39 if i%3==0 else .356)],
                   .009,"light" if open_ else "gold",HEAD,6)
    if k=="commander":
        morph(obs["KK_Banner"],lambda x,y,z:(x*(1.52 if not open_ else 1.08),y,z-max(0,z-1.59)*.24*open_))
        for s in (-1,1):
            p.mantle(s,2 if s<0 else 1,.185,"wine","gold",.066)
            p.blade([(s*.088,-.108,1.183),(s*.167,-.175,1.004),(s*.193,-.171,.758),(s*.209,-.153,.543)],
                    [.039,.075,.072,.014],"wine",HIP)
        for i in range(3):
            p.cord([(-.135,-.123,1.556-i*.048),(-.037,-.201,1.483-i*.047),
                    (.119,-.133,1.451-i*.036)],.009,"gold",CHEST,7)
        if open_:
            p.blade([(-.083,-.038,1.876),(-.152,.042,1.943),(-.24,.157,1.919),(-.341,.236,1.839)],
                    [.029,.065,.053,.004],"wine",HEAD,"light",(0,0,1))
    if k=="knight":
        morph(obs["HS_Door"],lambda x,y,z:(x*(1.08 if open_ else 1.39),y,z+.12*max(0,z-1.2)))
        for s in (-1,1):
            p.mantle(s,3,.17,"bone","gold",.027)
            p.blade([(s*.061,-.064,1.835),(s*.092,-.052,1.919),(s*.126,.039,2.068)],
                    [.016,.036,.002],"gold",HEAD,"bone")
            p.blade([(s*.112,-.12,1.182),(s*.172,-.156,1.043),(s*.201,-.178,.701),(s*.287,-.134,.406)],
                    [.024,.069,.078,.005],"bone",HIP)
        p.seal((0,-.191,1.434),.094,"gold",split=open_)
        if open_:
            morph(obs["Cape"],lambda x,y,z:(x*(1.1+.22*max(0,1.35-z)),y,z+.16*max(0,1.26-z)))
            p.arc((0,.102,1.695),.383,8,172,.016,"light")
    if k=="greatdemon":
        for s in (-1,1):
            p.mantle(s,3,.201,"steel","light" if open_ else "dark",.058)
            for j in range(4):
                p.blade([(s*.162,-.138,1.519-j*.084),(s*.128,-.228,1.496-j*.084),
                         (s*(.089 if open_ else .009),-.233,1.417-j*.084)],
                        [.029,.056,.005],"steel",CHEST,"light")
        if open_:
            morph(obs["GD_Horns"],lambda x,y,z:(x*1.44,y,z+max(0,z-1.835)*.43))
            p.cord([(0,-.197,1.521),(0,-.239,1.408),(0,-.204,1.183)],[.023,.087,.009],"light")
    if k=="echo":
        morph(obs["EC_Tiles"],lambda x,y,z:(x+(1 if x>0 else -1)*(.011 if not open_ else .057)*sin(13*z),y,z))
        for s in (-1,1):
            for i in range(2 if not open_ else 4):
                x = s*(.252+i*.055)
                p.blade([(x,.134,1.543-i*.064),(x,.134,1.429-i*.064),(x,.134,1.23-i*.159)],
                        [.028,.043,.031],"light" if i%2 else "steel",CHEST,"dark")
    if k.startswith("mirror"):
        for s in (-1,1):
            if open_:
                p.blade([(s*.089,.132,1.557),(s*.209,.171,1.673),(s*.362,.217,1.879)],
                        [.018,.07,.002],"bone" if k.endswith("human") else "steel",CHEST,"light")
                p.arc((0,.149,1.319),.472,204 if s<0 else 17,316 if s<0 else 142,.009,"light")
        if open_:
            morph(obs["MR_Shards"],lambda x,y,z:(x*1.49,y,z+.042))
    if k=="anvil":
        enemy(p,k,obs)
        if open_:
            morph(obs["Ors_Block"],lambda x,y,z:(x*1.237,y,z+.089*abs(x)))
            for s in (-1,1):
                p.cord([(s*.096,-.225,1.367),(s*.197,-.237,1.46),(s*.355,-.194,1.469)],.019,"light")
