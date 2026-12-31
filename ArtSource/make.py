"""blender -b --factory-startup --python-exit-code 1 -P ArtSource/make.py
Authoring in metres, Y up, face +Z. Blender scene uses (X,-Z,Y).
"""
import bpy, bmesh, struct, random, math
from math import sin, cos, pi
from mathutils import Vector, Matrix
from pathlib import Path
root = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
rng = random.Random(427)
P = dict(cream='c2b9a2', pine='475955', spruce='324348', trim='ded7c3', sage='899170', brown='73503a',
         bark='483b31', dark='353b41', wood='987350', gold='ce9349', rust='864a36', brass='977348',
         white='e5dec9', leaf='607047', moss='48573c', sky='657a83', blue='4b6176', jean='334050',
         tan='d8a787', blush='c57f69', hair='422e25', plum='3e3a40', brick='834e39', coral='944437',
         mint='98a89e', black='242124', teal='496961', wool='865641', ochre='ad906d', shoe='443933')
def rgb(c): return bytes.fromhex(P.get(c,c))
def point(x,y,z): return Vector((x,-z,y))
def xyz(v): return (v.x,v.z,-v.y)
store = {}
def model(name):
    global bm, palette
    bm = bmesh.new()
    palette = []
    store[name] = bm,palette

def add(verts, faces, c, smooth=True, bevel=0, rot=(0,0,0), offset=(0,0,0)):
    if c not in palette: palette.append(c)
    rotmat = Matrix.Rotation(rot[1],3,'Z') @ Matrix.Rotation(rot[0],3,'X') @ Matrix.Rotation(-rot[2],3,'Y')
    pos = point(*offset)
    vv = [bm.verts.new(rotmat @ point(*v) + pos) for v in verts]
    ff = [bm.faces.new([vv[j] for j in indices]) for indices in faces]
    bmesh.ops.recalc_face_normals(bm,faces=ff)
    for f in ff:
        f.material_index = palette.index(c)
        f.smooth = smooth
    if bevel:
        geom = vv + list({e for v in vv for e in v.link_edges})
        res = bmesh.ops.bevel(bm,geom=geom,offset=bevel,segments=3,affect='EDGES',clamp_overlap=True,material=palette.index(c))
        for f in res['faces']: f.smooth = True

cube_faces = [(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]
def box(pos,size,c,r=.012,rot=(0,0,0)):
    x,y,z = [d*.5 for d in size]
    add([(i*x,j*y,k*z) for k in (-1,1) for j in (-1,1) for i in (-1,1)],cube_faces,c,False,min(r,x*.92,y*.92,z*.92),rot,pos)

def loft(pos,profile,c,n=16,rot=(0,0,0),smooth=True):
    # height, radii, optional forward offset
    vv,ff = [],[]
    for k,row in enumerate(profile):
        y,x,z,*extra = row
        for i in range(n):
            angle = 2*pi*i/n
            vv.append((x*sin(angle),y,z*cos(angle)+(extra[0] if extra else 0)))
            if k:
                a = (k-1)*n+i
                b = (k-1)*n+(i+1)%n
                ff.append((a,b,b+n,a+n))
    ff.extend([tuple(range(n-1,-1,-1)),tuple(range(len(vv)-n,len(vv)))])
    add(vv,ff,c,smooth,rot=rot,offset=pos)
def oval(pos,size,c,rot=(0,0,0),n=12,seg=8,smooth=True):
    x,y,z=size
    profile=[]
    for i in range(seg+1):
        a = (i/seg-.5)*pi*.975
        profile.append((y*sin(a),x*cos(a),z*cos(a)))
    loft(pos,profile,c,n,rot,smooth)
def post(a,b,r,c,top=None,n=9):
    d=Vector(b)-Vector(a)
    ang=(math.atan2(math.hypot(d.x,d.z),d.y),math.atan2(d.x,d.z),0)
    loft(a,[(0,r,r),(d.length,top or r,top or r)],c,n,ang,False)
def tube(coords,r,c):
    for a,b in zip(coords,coords[1:]): post(a,b,r,c,n=8)
    for p in coords[1:-1]: oval(p,(r,r,r),c,n=8,seg=4)
def hoop(pos,rx,ry,r,c):
    x,y,z=pos
    vs=[]; fs=[]; n=24; m=6
    for i in range(n):
        a=i*2*pi/n
        for j in range(m):
            b=j*2*pi/m
            vs.append((x+(rx+r*cos(b))*cos(a),y+(ry+r*cos(b))*sin(a),z+r*sin(b)))
            q=i*m+j; t=i*m+(j+1)%m
            fs.append((q,t,(t+m)%(m*n),(q+m)%(m*n)))
    add(vs,fs,c)
def foliage(x,y,z,size,c):
    oval((x,y,z),size,c,rot=(rng.random()*.3,rng.random(),.1),n=9,seg=6,smooth=False)
def flower(x,y,z,c,s=1):
    post((x,y,z),(x,y+.16*s,z),.008*s,'moss',n=5)
    for i in range(5):
        a=i*pi*.4
        oval((x+.036*s*cos(a),y+.16*s,z+.036*s*sin(a)),(.032*s,.017*s,.027*s),c,n=5,seg=3)
    oval((x,y+.174*s,z),(.024*s,.018*s,.024*s),'gold',n=6,seg=3)

# Interchangeable rigid segments, pivots at joints. Rest eyes look toward +Z.
for style in range(2):
    model('Head'+str(style))
    skin=['tan','d4a080'][style]
    loft((0,0,0),[(-.232,.057,.068,.04),(-.218,.133,.123,.036),(-.184,.175-.023*style,.16,.022),
        (-.098,.214-.01*style,.19,.012),(-.015,.221,.204),(.088,.219,.205),(.167,.188,.18),(.209,.126,.13),(.23,.05,.05)],skin,n=28)
    for i in (-1,1):
        oval((i*.214,-.036,0),(.041,.062,.047),skin)
        oval((i*.222,-.035,.035),(.021,.036,.014),'blush')
        oval((i*.133,-.092,.162),(.029,.01,.004),'cc856e',rot=(0,i*.62,0))
        if style: oval((i*.226,-.093,.016),(.015,.023,.014),'gold')
        else:
            for j in range(3): oval((i*(.081+j*.017),-.163+.008*j,.183-.008*j),(.004,.006,.003),'b66c4e',n=6,seg=4)
    oval((0,-.067,.207),(.037-.008*style,.045,.045),'c38367')
    if not style:
        for i in (-1,1):
            oval((i*.042,-.106,.201),(.055,.016,.018),'hair',rot=(0,i*.15,-i*.18))
    model('Eye'+str(style))
    oval((0,0,0),(.032,.029,.015),'white')
    oval((.002,-.002,.016),(.022,.023,.012),['hair','spruce'][style])
    oval((.004,0,.026),(.015,.018,.006),'black')
    oval((.011,.013,.032),(.004,.004,.002),'white',n=7,seg=4)
    model('Brow'+str(style))
    oval((0,0,0),(.058,.014-style*.004,.013),['hair','black'][style])
    model('Chest'+str(style))
    if style==0:
        loft((0,0,0),[(-.035,.163,.114),(.028,.193,.139),(.24,.212,.147),(.352,.226,.139),(.405,.183,.118),(.426,.094,.084)],'blue',n=20)
        box((0,.213,.143),(.024,.376,.018),'jean',.007)
        for i in (-1,1):
            box((.108*i,.356,.128),(.094,.123,.023),'jean',.012,(0,i*.23,-i*.54))
            box((.101*i,.218,.134),(.117,.106,.019),'536b7d',.018,(0,i*.26,0))
            box((.101*i,.254,.146),(.113,.029,.012),'819096',.004,(0,i*.26,0))
        for y in (.075,.155,.235,.315): oval((0,y,.159),(.011,.011,.007),'gold',n=8,seg=5)
    else:
        loft((0,0,0),[(-.04,.16,.113),(-.027,.192,.134),(.024,.207,.141),(.11,.209,.157),(.32,.196,.149),(.38,.178,.125),(.411,.094,.083)],'wool',n=22)
        loft((0,0,0),[(-.04,.185,.134),(.018,.208,.146)],'rust',n=22)
        for y in (.206,.259): loft((0,0,0),[(y,.206,.158),(y+.024,.205,.157)],'ochre',n=22)
        loft((0,0,0),[(.39,.118,.098),(.444,.105,.092)],'rust',n=20)
    model('Upper'+str(style))
    loft((0,0,0),[(-.273,.069,.076),(-.219,.08,.081),(-.05,.092,.098),(.025,.083,.086),(.063,.053,.064),(.071,.018,.02)],['blue','wool'][style])
    model('Sleeve'+str(style))
    loft((0,0,0),[(-.227,.061,.061),(-.178,.074,.074),(-.057,.083,.083),(.009,.077,.075),(.055,.039,.045)],['blue','wool'][style])
    loft((0,0,0),[(-.24,.061,.061),(-.195,.078,.078)],['jean','rust'][style])
    model('Thigh'+str(style))
    loft((0,0,0),[(-.354,.076,.085),(-.278,.088,.096),(-.01,.102,.127),(.072,.093,.109)],['jean','plum'][style])
    model('Shin'+str(style))
    loft((0,0,0),[(-.34,.073,.078),(-.29,.082,.086),(-.105,.085,.094),(.015,.08,.081),(.059,.061,.057)],['jean','plum'][style])
    loft((0,0,0),[(-.33,.082,.09),(-.285,.086,.092)],['blue','66544e'][style])
model('Hand')
oval((0,-.05,0),(.055,.087,.063),'tan')
oval((.031,-.042,.039),(.031,.052,.034),'tan',(0,0,.34))
model('RightHand')
oval((0,-.05,0),(.055,.087,.063),'tan')
oval((-.031,-.042,.039),(.031,.052,.034),'tan',(0,0,-.34))
model('Boot')
box((0,.03,.044),(.184,.057,.306),'dark',.023)
box((0,.094,.043),(.18,.116,.292),'shoe',.05)
box((0,.133,-.023),(.161,.122,.167),'brown',.036)
for z in (.055,.097): box((0,.151,z),(.114,.012,.013),'cream',.005)
model('Neck')
post((0,0,0),(0,.155,0),.081,'tan',n=16)
model('Hair0')
oval((0,.14,-.048),(.236,.15,.206),'hair',n=20)
for i in (-1,1):
    oval((i*.2,.069,-.025),(.044,.109,.115),'hair')
    oval((i*.199,.011,.063),(.025,.069,.045),'hair')
for i in range(7):
    x=(i-3)*.06
    oval((x,.18+.037*cos(i*1.35),.135-.081*(x/.18)**2),(.087,.075,.09),'683d2c' if i%2 else 'hair',(.12,.2,.3))
model('Hair1')
oval((0,.129,-.042),(.234,.145,.218),'2d2736',n=20)
for i in (-1,1): oval((.207*i,.058,-.064),(.039,.118,.118),'2d2736')
for j in range(4):
    oval((-.128+j*.073,.157+.017*j,.144),(.112,.052,.072),'433246' if j%2 else '372738',rot=(0,.08,-.42))
model('Hair2')
oval((0,.122,-.048),(.235,.15,.221),'brown',n=20)
oval((0,.215,-.18),(.147,.14,.135),'wood')
oval((.079,.152,.136),(.167,.077,.076),'brown',rot=(0,.25,-.36))
model('Specs')
for i in (-1,1):
    hoop((i*.098,-.017,.222),.079,.07,.009,'black')
    post((i*.177,.002,.22),(i*.226,-.001,0),.009,'black')
post((-.022,-.007,.222),(.022,-.007,.222),.01,'black')
for j,curve in enumerate([.001,.014,-.013,-.009]):
    model('Mouth'+str(j))
    tube([(x*.016,-.139+curve*(x/3)**2,.196-.007*(x/3)**2) for x in range(-3,4)],.007,'803d39')
model('Apple')
loft((0,0,0),[(.003,.038,.039),(.019,.074,.074),(.079,.103,.096),(.131,.103,.101),(.17,.089,.091),(.185,.061,.063),(.17,.019,.018)],'de342b',n=18)
post((0,.163,0),(.029,.247,0),.01,'bark')
oval((-.029,.23,0),(.063,.016,.027),'leaf',(.2,0,-.39))
oval((.054,.141,.077),(.016,.022,.006),'ff9970',(.24,.6,.1))

# Furniture, the garden and the cutaway house
model('Table')
for i in (-1,1):
    for j in (-1,1):
        post((i*.454,0,j*.317),(i*.454,.73,j*.317),.045,'brown',.065)
box((0,.642,0),(1.05,.132,.747),'wood',.025)
box((0,.744,0),(1.22,.104,.896),'af825f',.047)
box((.286,.802,0),(.302,.01,.879),'teal',.004)
for x in (.184,.39): box((x,.809,0),(.012,.006,.875),'trim',.002)
loft((.352,.81,.182),[(0,.068,.068),(.158,.081,.081),(.168,.078,.078)],'white')
post((.352,.979,.182),(.352,.982,.182),.07,'bark',n=24)
hoop((.273,.899,.182),.048,.052,.013,'white')
model('Plate')
loft((0,0,0),[(0,.118,.118),(.022,.174,.174),(.049,.193,.193),(.052,.185,.185),(.026,.13,.13)],'white',n=28)
model('Chair')
for i in (-1,1):
    for j in (-1,1): box((i*.19,.22,j*.18),(.059,.44,.062),'brown')
    box((i*.19,.7,.18),(.065,.63,.064),'wood')
box((0,.45,0),(.51,.092,.493),'wood',.036)
for y in (.78,.935): box((0,y,.18),(.46,.104,.06),'wood')
model('Bed')
for i in (-1,1):
    for j in (-1,1): box((i*.395,.154,j*.864),(.103,.302,.11),'brown')
    box((i*.438,.274,0),(.096,.206,1.98),'wood',.03)
box((0,.56,.942),(.979,.83,.112),'brown',.054)
for x in range(-3,4): box((x*.128,.696,.879),(.114,.466,.048),'wood',.021)
box((0,.438,0),(.911,.239,1.84),'trim',.087)
box((0,.62,.578),(.774,.164,.421),'white',.08,(.085,0,0))
for i in range(-2,3):
    for j in range(7):
        box((i*.183,.561,-.827+.18*j),(.202,.129,.207),['697e7b','81908b','586f6c'][(j+i)%3],.044)
box((0,.604,.293),(.948,.117,.164),'mint',.048)
box((0,.376,-.945),(.982,.29,.098),'wood',.039)
model('Fridge')
box((0,.93,0),(.846,1.84,.77),'bcb9aa',.078)
for y,h in ((.587,1.042),(1.47,.656)):
    box((0,y,-.374),(.81,h,.127),'white',.053)
    box((-.293,y+.078,-.462),(.055,.315,.054),'spruce')
for x,y,c in ((.155,1.36,'gold'),(-.05,1.535,'rust'),(.19,.869,'blue')):
    box((x,y,-.451),(.106,.098,.023),c,.01,(0,0,.2))
model('Lamp')
post((0,.036,0),(0,1.43,0),.027,'brass')
post((0,0,0),(0,.045,0),.216,'spruce',n=18)
loft((0,1.325,0),[(0,.311,.311),(.343,.182,.182)],'gold',n=18,smooth=False)
model('Picture')
box((0,0,0),(1.24,.878,.073),'brown',.024)
box((0,0,-.038),(1.14,.774,.016),'white',.003)
box((0,0,-.054),(1.024,.649,.019),'sky',.006)
oval((-.28,.137,-.069),(.113,.112,.014),'gold',n=20)
box((0,-.173,-.072),(1.014,.29,.017),'sage',.012)
for i in range(-2,3):
    x=i*.202
    post((x,-.154,-.095),(x,.126-.049*(i%3),-.095),.084,'pine',.005,n=7)
box((.161,-.158,-.124),(.258,.171,.025),'white',.003)
box((.161,-.059,-.141),(.33,.072,.036),'rust',.009)
box((.106,-.178,-.151),(.045,.109,.013),'brown',.005)
box((.213,-.139,-.151),(.058,.059,.013),'teal',.005)
model('Shelf')
box((0,0,0),(1.48,.065,.285),'wood',.012)
for i in (-1,1):
    box((.526*i,-.118,-.09),(.067,.214,.057),'brown')
    box((.526*i,-.108,0),(.062,.253,.057),'brown',.008,(.826,0,0))
for i,c in enumerate(['jean','gold','b14c2e','teal','blue','rust']):
    h=.276+.052*(i%3)
    box((.038+i*.092,h/2+.033,0),(.087,h,.198),c,.008)
    box((.038+i*.092,h-.043,.102),(.074,.029,.01),'cream',.003)
loft((-.426,.034,0),[(0,.076,.076),(.138,.124,.124),(.166,.117,.117)],'rust',n=12)
for i in range(7):
    a=2*pi*i/7
    oval((-.426+cos(a)*.098,.269,sin(a)*.088),(.073,.159,.036),['moss','leaf','sage'][i%3],(.74,a+pi/2,0),n=8,seg=4)
model('FlowerBox')
box((0,.042,0),(.892,.18,.273),'wood',.012)
box((0,.139,0),(.825,.016,.232),'bark',.006)
for j in range(6):
    x=j*.138-.35
    oval((x,.22,.038),(.126,.096,.099),['leaf','moss'][j%2],n=7,seg=4)
    flower(x,.196,-.029,['coral','gold','white'][j%3],1.18)
model('Floor')
for j in range(20):
    for i in range(4):
        length=1.75
        box((-.5*(7-length)+length*i,.018,-2.375+.25*j),(length-.008,.044,.246),rng.choice(['9d7958','86654d','916e52','a07b5b']),.004)
for cut in range(2):
    model('Low' if cut else 'Wall')
    h=.32 if cut else 2.45
    box((0,h/2,0),(1.001,h,.166),'cream',.005)
    for i in (-1,1):
        if not cut:
            box((0,.544,i*.084),(.999,.911,.013),'8c9482',.002)
            box((0,1.008,i*.086),(.997,.039,.033),'pine',.003)
        box((0,.11,i*.085),(1,.19,.055),'755037')
        box((0,h-.049,i*.086),(1,.1,.049),'white')
    box((0,h,0),(1,.036,.187),'wood',.008)
model('Window')
for y,h in ((.425,.85),(2.263,.375)):
    box((0,y,0),(1.002,h,.167),'cream',.007)
for x in (-.475,.475): box((x,1.458,0),(.059,1.25,.17),'cream')
for sign in (-1,1):
    for x in (-.414,0,.414): box((x,1.458,.082*sign),(.064,1.238,.08),'pine')
    for y in (.854,1.68,2.079): box((0,y,.082*sign),(.92,.065,.09),'pine')
    box((0,.806,.129*sign),(1,.083,.176),'white')
    for i in (-1,1):
        for j in range(3): box((i*(.25+j*.061),1.504,.138*sign),(.077,.983,.049),'ded6c0' if j%2 else 'cec1a8',.021,(0,0,-i*.122))
box((0,1.458,0),(.815,1.228,.025),'sky')
box((0,.114,0),(1,.18,.21),'wood')
box((0,2.425,0),(1,.06,.2),'white')
model('DoorFrame')
for i in (-1,1): box((i*.464,1.076,0),(.084,2.16,.22),'pine')
box((0,2.284,0),(1,.349,.184),'cream')
box((0,2.125,0),(1.082,.127,.258),'pine')
model('Door')
box((.416,1.018,0),(.832,2.028,.088),'teal',.021)
for i in (-1,1):
    for x in (.225,.596):
        box((x,.563,i*.045),(.302,.775,.046),'spruce')
        box((x,1.48,i*.045),(.302,.776,.046),'sky')
    oval((.753,1.029,i*.086),(.048,.05,.05),'gold')
model('Roof')
for i in (-1,1):
    for k in range(12):
        box((0,3.717-.104*k,i*(.126+k*.24)),(7.632,.128,.31),['a84d38','ba5941','bd6247'][k%3],.04,(i*.411,0,0))
    add([(i*3.47,2.4,-2.5),(i*3.47,2.4,2.5),(i*3.47,3.77,0),(i*3.39,2.4,-2.5),(i*3.39,2.4,2.5),(i*3.39,3.77,0)],[(0,1,2),(3,5,4),(0,3,4,1),(1,4,5,2),(0,2,5,3)],'cream',False)
    for j in (-1,1):
        box((3.745*i,3.079,j*1.41),(.148,.196,3.18),'white',.021,(j*.408,0,0))
post((-3.83,3.78,0),(3.83,3.78,0),.128,'brick',n=12)
box((1.96,3.59,.85),(.525,1.35,.61),'brick')
box((1.96,4.217,.85),(.63,.121,.725),'dark')
model('Bench')
for i in (-1,1):
    for j in (-1,1): box((i*.703,.231,j*.174),(.077,.462,.072),'spruce')
    box((i*.703,.708,.224),(.072,.711,.074),'spruce')
for z in (-.184,0,.184): box((0,.473,z),(1.895,.075,.153),'wood',.024)
for y in (.77,.98): box((0,y,.224),(1.895,.145,.081),'wood',.024)
model('Tree')
post((0,0,0),(.037,2.33,-.073),.198,'bark',.101,n=10)
for j in range(6):
    a=j*2*pi/6
    x,z=cos(a),sin(a)
    post((0,.94+.15*j,0),(.964*x,2.414,.964*z),.098,'brown',.052)
    post((0,.32,0),(.4*x,.012,.4*z),.137,'bark',.058,n=6)
    foliage(x*.827,2.431+rng.random()*.368,z*.827,(.952,.964,.882),['50633d','617144','667044'][j%3])
    foliage(x*.69,3.27+rng.random()*.54,z*.69,(.843,.814,.828),['787f45','6b7746'][j%2])
    for m in (-1,1):
        oval((x*1.594+m*.16,2.584,z*1.594+m*.156),(.085,.093,.092),'coral',n=8,seg=4)
foliage(0,3.86,0,(1.06,1.05,.977),'7b8247')
model('Bush')
for i in range(6):
    a=i*2*pi/6
    foliage(.338*sin(a),.366,.285*cos(a),(.388,.409,.362),['moss','53653f','687343'][i%3])
foliage(0,.633,0,(.47,.39,.441),'leaf')
model('Fence')
for i in range(8):
    x=i*.25-.875
    box((x,.538,0),(.204,1.02+.047*sin(i*3),.076),'98795a',.024)
for y in (.281,.753): box((0,y,.08),(2,.096,.093),'wood')
model('Plank')
box((0,0,0),(.138,.064,.952),'wood',.009)
model('Stack')
for i in range(5):
    for j in range(4):
        box((0,.042+i*.082,(j-1.5)*.198),(.945,.08,.189),['wood','b38d66','946443'][(i+j)%3],.007)
for x in (-.323,.323): box((x,.212,0),(.034,.431,.816),'pine',.01)
model('Post')
box((0,.7,0),(.153,1.418,.153),'brown')
box((0,1.326,0),(.481,.405,.451),'brick',.087)
box((0,1.413,-.231),(.376,.04,.034),'dark')
box((0,1.591,0),(.531,.107,.495),'rust',.042)
model('Patch')
for i in range(21):
    x,z=rng.uniform(-.476,.476),rng.uniform(-.43,.43)
    for j in (-1,1):
        add([(x-.024,0,z),(x+.024,0,z+.023),(x+.064*j,rng.uniform(.064,.18),z+.033),(x,.005,z-.021)],[(0,1,2),(0,3,1),(0,2,3),(1,3,2)],rng.choice(['626d43','58623e','969557']),False)
# Dry meadow grass. No repeating flower clusters.
model('Ground')
box((12,-.292,12),(24,.565,24),'717951',.21)
box((12,-.727,12),(23.944,.718,23.944),'ab7350',.29)
for j in range(12):
    for i in range(2):
        box((10.995+i,.005,j+.49),(.927,.074,.921),rng.choice(['a89982','989181','a49c88']),.037,(0,rng.uniform(-.04,.04),0))
for j in range(4):
    box((12.472+j,.005,5.51),(.905,.074,.887),'9c927c',.037,(0,.02,0))
for i in range(270):
    x,z=rng.uniform(.3,23.7),rng.uniform(.3,23.7)
    if 10.1<x<12.9 and z<11: continue
    oval((x,-.011,z),(rng.uniform(.096,.421),.009,rng.uniform(.06,.274)),rng.choice(['7a8058','67724d','868657']),n=7,seg=3,smooth=False)
model('Rug')
box((0,.048,0),(2.173,.029,1.682),'713e30')
box((0,.064,0),(2.046,.009,1.556),'ad8a68')
box((0,.071,0),(1.93,.009,1.44),'774637')
for i in range(-2,3):
    box((i*.357,.077,0),(.221,.007,.221),'bf9972',.002,(0,pi/4,0))
for name,c in [('Mark','ffe4a0'),('Target','ffffff'),('Deny','e75644')]:
    model(name)
    for k in range(32):
        a=k*2*pi/32
        box((.438*sin(a),.009,.438*cos(a)),(.088,.017,.041),c,0,(0,a,0))
model('Ghost')
box((0,.29,0),(1,.578,.096),'88b7b1')
model('Blocked')
box((0,.29,0),(1,.578,.096),'ee5343')
# Steel framed joiner's bench, scarred boards, vice, tool rack and motor.
model('Joinery')
for x in (-.43,.43):
    for z in (-.29,.29):
        box((x,.414,z),(.068,.828,.061),'dark',.004)
        box((x,.024,z),(.119,.04,.119),'black',.005)
    box((x,.254,0),(.049,.044,.703),'spruce')
    box((x,1.176,.352),(.049,.76,.048),'brown')
for j in range(5):
    box((0,.831,.146*(j-2)),(1.038,.083,.143),['966b49','a07a54','af845f','99704f','9f7652'][j],.004)
box((0,.254,0),(.907,.058,.62),'wood')
box((-.11,.47,0),(.52,.338,.432),'pine')
box((-.11,.554,-.212),(.523,.053,.024),'spruce')
box((-.11,.557,-.242),(.084,.071,.023),'brass')
box((0,1.268,.372),(.945,.484,.038),'brown')
for j in range(6):
    x=-.325+j*.132
    box((x,1.253,.333),(.046,.264,.039),'859194',.004)
    post((x,1.34,.329),(x,1.47,.329),.034,'wood' if j%2==0 else 'rust')
box((0,1.235,.297),(.921,.043,.039),'dark')
box((-.351,.882,-.338),(.219,.121,.19),'spruce')
box((-.351,.912,-.456),(.231,.107,.041),'dark')
post((-.378,.81,-.503),(-.32,1.016,-.503),.013,'889597')
box((.334,.935,.176),(.233,.108,.222),'gold')
box((.334,.993,.176),(.12,.027,.086),'black')
for i in range(12):
    box((rng.uniform(-.42,.42),.873,rng.uniform(-.28,.28)),(rng.uniform(.031,.153),.002,.004),'bark',0,(0,rng.uniform(-.43,.43),0))
model('Saw')
box((0,-.055,.084),(.018,.096,.399),'aab0a9',.004)
box((0,.008,-.064),(.062,.089,.147),'rust',.012)
box((0,.011,-.066),(.068,.047,.085),'dark',.012)
for i in range(16):
    box((0,-.105,-.099+i*.024),(.014,.019,.019),'88918b',0,(.72,0,0))
model('Hammer')
post((0,-.104,0),(0,.224,0),.023,'wood')
box((0,.223,0),(.073,.073,.192),'dark')
box((0,.223,.097),(.065,.065,.044),'a6b0ae')
model('Parcel')
for i in range(3):
    box((0,.04+.067*i,0),(.88,.065,.281),['ae815c','895f41','956743'][i],.006)
for x in (-.32,.32):
    box((x,.108,0),(.02,.221,.287),'spruce',.003)
model('OrderTable')
for i in (-1,1):
    for j in (-1,1):
        box((.395*i,.334,.271*j),(.072,.668,.071),'wood',.009)
    box((0,.609,.264*i),(.811,.119,.047),'8e6241')
    box((.395*i,.609,0),(.047,.119,.52),'8e6241')
for j in range(4):
    box((0,.704,(j-1.5)*.167),(.958,.072,.164),['af8259','bc9068','ae7956','b58862'][j],.009)
for name,c in [('QuietTile','729699'),('LoudTile','b88649')]:
    model(name)
    for i in (-1,1):
        for j in (-1,1):
            box((.375*i,.001,.456*j),(.196,.014,.032),c,0)
            box((.456*i,.001,.375*j),(.032,.014,.196),c,0)
model('Fir')
post((0,0,0),(.083,4.74,.061),.14,'bark',.042)
for j in range(9):
    y=.637+.47*j
    r=1.08-.092*j
    for i in range(7):
        a=2*pi*i/7+j*2
        x,z=cos(a),sin(a)
        rr=r*rng.uniform(.78,1.18)
        add([(0,y+.942,0),(rr*x,y,rng.uniform(.85,1.2)*rr*z),(rr*.618*cos(a+.61),y+.296,rr*.618*sin(a+.61)),
             (rr*.731*cos(a-.61),y+.217,rr*.731*sin(a-.61)),(.1*x,y+.165,.1*z)],
             [(0,1,2),(0,3,1),(1,4,2),(4,1,3),(0,2,4),(0,4,3)],rng.choice(['384b3d','3d5143','455a48','576448']) if j<6 else rng.choice(['54694e','657657','5a6c58']),False)
model('Weeds')
for i in range(30):
    x,z=rng.uniform(-.52,.52),rng.uniform(-.54,.54)
    a=rng.uniform(-.06,.06)
    add([(x-.009,0,z),(x+.009,0,z+.009),(x+a,rng.uniform(.11,.35),z+.036),(x,.016,z-.021)],[(0,1,2),(0,3,1),(0,2,3),(1,3,2)],rng.choice(['817857','918557','73684a','9a935f']),False)
model('BareTree')
post((0,0,0),(.128,2,0),.133,'bark',.084)
for j in range(9):
    a=j*2.39
    y=1.34+j*.108
    point1=(.089,y,0)
    for k in range(3):
        point2=(point1[0]+cos(a)*(.512-.044*k),point1[1]+rng.uniform(.27,.687),point1[2]+sin(a)*.416)
        post(point1,point2,.076-.021*k,'bark',.051-.021*k,n=6)
        tip=(point2[0]+cos(a+1.23)*.45,point2[1]+.357,point2[2]+sin(a+1.23)*.48)
        post(point2,tip,.024,'bark',.009,n=5)
        point1=point2
        a+=.441
model('Deck')
for i in range(5): box((0,.006,(i-2)*.2),(.995,.048,.196),['957452','997b5e','866449'][i%3],.005)
model('Sheet')
box((0,0,0),(1,.073,1),'505859',.006)
for i in range(8): box(((i-3.5)*.125,.038,0),(.056,.026,1),'686f6f',.004)
exec((root/'ArtSource/terminus.py').read_text())
exec((root/'ArtSource/bedroom.py').read_text())
model('Metre')
box((0,.5,0),(1,1,1),'white',0)

# Export indexed vertices split at hard edges and box projection seams.
materials={}
def surface(c):
    if c not in materials:
        m=bpy.data.materials.new(name=c)
        m.diffuse_color=tuple((a/255)**2.2 for a in rgb(c))+(1,)
        materials[c]=m
    return materials[c]
out = root/'Assets/Socium/Art/Resources/Yard.bytes'
total=0
with out.open('wb') as f:
    f.write(b'YARD02')
    f.write(struct.pack('<i',len(store)))
    for i,(name,(bm,pal)) in enumerate(store.items()):
        bm.normal_update()
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        for c in pal: me.materials.append(surface(c))
        ob=bpy.data.objects.new(name,me)
        bpy.context.collection.objects.link(ob)
        ob.location=(i%9*5,-(i//9)*5,0)
        if name=='Ground': ob.location=(60,0,0)
        assert not me.validate(verbose=True), name
        me.update()
        uv=me.uv_layers.new(name='Metres')
        for face in me.polygons:
            n=face.normal
            axis=max(range(3),key=lambda j: abs(n[j]))
            for lid in face.loop_indices:
                p=me.vertices[me.loops[lid].vertex_index].co
                uv.data[lid].uv=(p[(axis+1)%3],p[(axis+2)%3])
        me.calc_loop_triangles()
        unique={}; indices=[]
        for t in me.loop_triangles:
            c=rgb(pal[t.material_index])
            if t.area < 1e-12: continue
            for lid in t.loops:
                p=me.vertices[me.loops[lid].vertex_index].co
                n=me.corner_normals[lid].vector
                assert .98<n.length<1.02, (name,n)
                key=struct.pack('<8f',*xyz(p),*xyz(n),*uv.data[lid].uv)+c+b'\xff'
                indices.append(unique.setdefault(key,len(unique)))
        assert 0<len(unique)<65536 and len(indices)%3==0, (name,len(unique))
        f.write(struct.pack('<B',len(name))+name.encode())
        f.write(struct.pack('<ii',len(unique),len(indices)))
        f.writelines(unique)
        f.write(struct.pack('<%dH'%len(indices),*indices))
        total+=len(indices)//3
        print(name,len(unique),len(indices)//3)
print('Verified',len(store),'models,',total,'triangles in',out)
(root/'Artifacts').mkdir(exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Artifacts/Library.blend'),compress=True)
