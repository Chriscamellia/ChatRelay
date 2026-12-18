"""Render the original ChatRelay kitten. Run with Blender 4.5 in background mode.

blender -b --factory-startup -t 4 -P art/kitten.py -- --out src/kitten --style bonnet --gpu
Repeat with --style pastry to render the second coat.
The app only uses the transparent PNGs. Blender is a build-time art tool.
"""
import argparse
from math import pi, radians, sin, cos
from pathlib import Path
import sys

import bpy
import numpy as np
from mathutils import Vector


POSES = ("rest", "awake", "work", "tap", "blink", "ask", "wave", "done", "oops", "read", "think", "stretch", "sign", "cheer")
parser = argparse.ArgumentParser()
parser.add_argument("--out", type=Path, default=Path("src/kitten"))
parser.add_argument("--size", type=int, default=256)
parser.add_argument("--samples", type=int, default=20)
parser.add_argument("--gpu", action="store_true")
parser.add_argument("--style",choices=("bonnet","pastry"),default="bonnet")
parser.add_argument("--poses", nargs="+", choices=POSES, default=POSES)
args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
args.out = args.out / args.style
args.out.mkdir(parents=True, exist_ok=True)


def linear(s):
    def channel(i):
        c = int(s[i:i + 2], 16) / 255
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055)**2.4
    return tuple(channel(i) for i in (0, 2, 4)) + (1,)


def material(name, color, rough=0.75, sheen=0, metal=0, emission=0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    for key, value in (("Base Color", linear(color)), ("Roughness", rough),
                       ("Metallic", metal), ("Sheen Weight", sheen),
                       ("Emission Color", linear(color)), ("Emission Strength", emission)):
        bsdf.inputs[key].default_value = value
    bsdf.inputs["Specular IOR Level"].default_value = 0.22 if rough > 0.45 else 0.44
    return mat


def mesh(name, vertices, polygons, materials):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], polygons)
    data.update()
    for m in materials:
        data.materials.append(m)
    data.polygons.foreach_set("use_smooth", np.ones(len(polygons), dtype=bool))
    return link(name, data)


def link(name, data):
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return obj


def bead(name, p, scale, mat, tilt=0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40, ring_count=24, location=p)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    obj.rotation_euler.y = radians(tilt)
    obj.data.materials.append(mat)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def stroke(name, points, size, mat, ends=0.6):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.resolution_u = 8
    curve.bevel_depth = size
    curve.bevel_resolution = 4
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for p, c in zip(spline.bezier_points, points):
        p.co = c
        p.handle_left_type = p.handle_right_type = "AUTO"
    spline.bezier_points[0].radius = spline.bezier_points[-1].radius = ends
    curve.materials.append(mat)
    return link(name, curve)


def norm(v):
    return v / np.maximum(1e-8, np.linalg.norm(v, axis=-1, keepdims=True))


def spow(x, n):
    return np.sign(x) * np.abs(x)**n


def plush(name, center, scale, mats, count, length, seed, paint=None, curve=None, power=1.0, tilt=0):
    """Generate the surface and rooted, tapered strands from the same parametrization."""
    a = radians(tilt)
    rotate = np.array(((cos(a), 0, -sin(a)), (0, 1, 0), (sin(a), 0, cos(a))))
    def local(u, v):
        x, y, z = np.sin(u)*np.cos(v), -np.cos(u)*np.cos(v), np.sin(v)
        if power != 1.0:
            x, y, z = [spow(b, power) for b in (x, y, z)]
        if curve is not None:
            x, y, z = curve(x, y, z)
        return np.stack((x, y, z), axis=-1)

    def surface(u, v):
        return local(u, v)*scale @ rotate + center

    nx, nz = (124, 76) if paint else (52, 32)
    uu, vv = np.meshgrid(np.arange(nx)*2*pi/nx, np.linspace(-pi/2, pi/2, nz+1))
    verts = surface(uu, vv).reshape(-1, 3)
    polys = [(j*nx+i, j*nx+(i+1)%nx, (j+1)*nx+(i+1)%nx, (j+1)*nx+i)
             for j in range(nz) for i in range(nx)]
    obj = mesh(name, verts.tolist(), polys, mats)
    if paint:
        p = local(uu[:-1]+pi/nx, vv[:-1]+pi/(2*nz))
        obj.data.polygons.foreach_set("material_index", paint(*p.reshape(-1, 3).T).astype(np.int32))

    if not count:
        return obj
    rng = np.random.default_rng(seed)
    u = rng.uniform(-pi, pi, count)
    v = np.arcsin(rng.uniform(-1, 1, count))
    root = surface(u, v)
    du = surface(u+0.001, v)-surface(u-0.001, v)
    dv = surface(u, v+0.001)-surface(u, v-0.001)
    normal = norm(np.cross(du, dv))
    fuzz = rng.normal(0, 0.28, root.shape)
    sweep = normal * (0.88, 0.62, 0.9) + fuzz + (0, 0, -0.34)
    strand = length*rng.uniform(0.56, 1.52, (count, 1))
    mid = root + strand*(normal*0.46 + sweep*0.14)
    tip = root + strand*(normal*0.22+sweep*0.83)
    points = np.stack((root-0.003*normal, mid, tip), axis=1)
    colors = paint(*local(u, v).T) if paint else None
    # Keep one curves object per dyed area, including on renderers where
    # per-curve material attributes are ignored.
    for i, mat in enumerate(mats):
        block = points[colors == i] if paint else points
        if not len(block):
            continue
        hair = bpy.data.hair_curves.new(name + " · " + mat.name)
        hair.add_curves([3]*len(block))
        hair.attributes["position"].data.foreach_set("vector", block.astype(np.float32).ravel())
        radii = hair.attributes.get("radius")
        if radii is None:
            radii = hair.attributes.new("radius", "FLOAT", "POINT")
        radii.data.foreach_set("value", np.tile(np.array([.0036, .0026, .00018], np.float32), len(block)))
        hair.materials.append(mat)
        link(name+" · pile", hair)
    return obj



def star(label, center, size, mat, angle=0):
    # A puffy five-point cookie with soft edges.
    points, faces = [], []
    facets = 80
    for k in range(23):
        v = pi*(k/22-.5)
        for j in range(facets):
            a = j*2*pi/facets
            r = size*(.826+.179*cos(5*a)+.014*cos(10*a))*cos(v)
            points.append((center[0]+r*sin(a+angle), center[1]-size*.334*sin(v), center[2]+r*cos(a+angle)))
            if k:
                b = (k-1)*facets+j
                c = (k-1)*facets+(j+1)%facets
                faces.append((b, b+facets, c+facets, c))
    return mesh(label, points, faces, [mat])


def glaze(obj, base, blush, cheeks):
    # Velvety matte vinyl with a printed peach gradient at each cheek.
    attr = obj.data.color_attributes.new("Tint", "FLOAT_COLOR", "POINT")
    p = np.empty(len(obj.data.vertices)*3, np.float32)
    obj.data.vertices.foreach_get("co",p)
    x,y,z = p.reshape((-1,3)).T
    cx,cz = cheeks
    f = np.exp(-((np.abs(x)-cx)/.171)**2-((z-cz)/.11)**2)*.86
    f = f.reshape(-1,1)
    colors = (1-f)*np.array(linear(base)) + f*np.array(linear(blush))
    attr.data.foreach_set("color", colors.astype(np.float32).ravel())
    tree = obj.data.materials[0].node_tree
    tint = tree.nodes.new("ShaderNodeVertexColor")
    tint.layer_name = "Tint"
    tree.links.new(tint.outputs["Color"],tree.nodes["Principled BSDF"].inputs["Base Color"])


def bonnet(x, y, z):
    r = np.sqrt((x/.805)**2 + ((z+.138)/.768)**2)
    return (x*(1-.057*z), y+np.where(y<0,.28*np.exp(-(r/.77)**4)
            -.105*np.exp(-((r-.956)/.18)**2),0),z)


def pastry(x,y,z):
    # Warm patches framing the face, a little milk-colored part at the centre.
    crown = (z>.39+.22*np.cos((x+.24)*5.6)) & (x<.33)
    other = ((x-.799)/.42)**2 + ((z-.603)/.635)**2 < 1
    return np.where(crown | other, 0, 1)


def face(pose):
    sleepy = pose=="rest"
    happy = pose in ("done","stretch","cheer")
    asking = pose in ("ask","wave","sign")
    sad = pose=="oops"
    working = pose in ("work","tap","blink","read")
    cap = args.style=="bonnet"
    fur = material("Biscuit pile","F9B475" if cap else "E5A265",sheen=.24)
    cream = material("Milk foam","FFF6E1",sheen=.15)
    ear = material("Strawberry mochi","F6978C",sheen=.18)
    blush = material("Peach embroidery","FF948A",sheen=.22)
    ink = material("Cocoa piping","502827",.62)
    ginger = material("Mocha","72412F",.46)
    glass = material("Chestnut glass","29161B",.155)
    iris = material("Amber","A15832",.242)
    pupil = material("Pupil","180D15",.184)
    lit = material("Vanilla glints","FFF9F0",.24,emission=2.85)
    nose = material("Raspberry","A24544",.35)
    leaf = material("Peppermint","43ACA0",.54)
    mint = material("Light mint","92DAB7",.48)
    star_mat = material("Honey glaze","FFBC33",.26,metal=.16)
    pivot = bpy.data.objects.new("Head joint",None)
    bpy.context.collection.objects.link(pivot)
    pivot.location=(-.075,-.095,1.758)
    before=set(bpy.context.scene.objects)
    scale=(1.125,.828,.946)
    if cap:
        plush("Bonnet",(0,0,0),scale,[fur],105000,.066,214,curve=bonnet,power=.96)
        porcelain=material("Warm porcelain","FFF1DB",.615)
        mask=plush("Visor",(0,-.561,-.108),(.936,.397,.706),[porcelain],
                   0,.0,115,curve=head_shape,power=.946)
        glaze(mask,"FFF0D9","FA877B",(.536,-.294))
        def front(x,z):
            p=2/.946
            rz = (z+.108)/.706
            return -.561-.397*max(.014,1-abs(x/(.936*(1-.06*rz)))**p-abs(rz)**p)**(1/p)
    else:
        plush("Sweet bun",(0,0,0),scale,[fur,cream],108000,.054,211,
              pastry,head_shape,power=.93)
        def front(x,z):
            p=2/.93
            return -.063-scale[1]*max(.02,1-abs(x/(scale[0]*(1-.06*z/scale[2])))**p-abs(z/scale[2])**p)**(1/p)
    for side in (-1,1):
        def taper(x,y,z):
            return x*(1-.402*z),y*(1-.338*z),z
        tilt=side*(56 if sad else (31 if side==1 else 23))
        plush("Puff ear",(side*.737,.032,.684),(.348,.244,.463),[fur],
              13100,.055,27+side,curve=taper,tilt=tilt)
        plush("Lining",(side*.771,-.15,.752),(.229,.099,.326),[cream],
              7800,.037,82+side,curve=taper,tilt=tilt)
        plush("Ear inset",(side*.785,-.211,.782),(.164,.068,.229),[ear],
              5100,.027,79+side,curve=taper,tilt=tilt)

    # The off-centre star and two mint leaves are visible even at tray scale.
    bead("Sugar leaf",(.505,-.593,.754),(.106,.092,.203),leaf,-42)
    bead("Dew",(.806,-.593,.712),(.101,.101,.172),mint,54)
    star("Shooting star",(.675,-.748,.561),.225,star_mat,.174)
    bead("Sugar glint",(.622,-.823,.637),(.022,.015,.022),lit)

    for side in (-1,1):
        x=side*(.357 if cap else .392)
        z=-.116 if cap else -.087
        r=.182 if asking else .159 if cap else .179
        if happy or sleepy or pose=="blink":
            s=1 if happy else -1
            pts=[(x+h,front(x+h,z)-.033,z+s*(.04-.094*(h/.149)**2))
                 for h in (-.15,-.075,0,.075,.15)]
            stroke("Silk eyelid",pts,.032,ink,.19)
        else:
            y=front(x,z)-.022
            bead("Outer eye",(x,y,z),(r,.084,r*1.096),glass)
            bead("Toffee iris",(x,y-.026,z-.018),(r*.915,.067,r*.941),iris)
            bead("Soft pupil",(x,y-.05,z+.02),(r*.866,.056,r*.929),pupil)
            bead("Catchlight",(x-.047,y-.107,z+.079),(.047,.013,.048),lit)
            bead("Low glint",(x+.059,y-.095,z-.076),(.022,.013,.017),lit)
        if asking or sad:
            stroke("Brow",[(x+side*t,front(x+side*t,h)-.043,h)
                            for t,h in [(-.086,.191),(0,.174),(.076,.126)]],.023,ginger,.32)
        elif not sleepy:
            bead("Biscuit brow",(x-.024*side,front(x-.024*side,.176)-.022,.176),
                 (.076,.021,.028),ginger,side*6)
        if not cap:
            plush("Blush",(side*.583,front(.583,-.263),-.263),(.13,.032,.068),[blush],
                  510,.016,201+side)
        for dx,dz in ((.566,-.249),(.619,-.283)):
            bead("Star dust",(side*dx,front(dx,dz)-.021,dz),(.017,.018,.018),lit)
        for j in (0,1):
            pts = []
            for h in (0,.148,.29):
                wx=side*(.805+h)
                pts.append((wx,-.854+h*.871,-.207-.091*j+h*(.22-.375*j)))
            stroke("Whisker",pts,.009,ginger,.24)

    y=front(0,-.179)
    bead("Heart nose",(0,y-.021,-.179),(.071,.051,.046),nose)
    bead("Nose light",(-.018,y-.071,-.166),(.012,.007,.01),lit)
    if asking or sad:
        bead("Oh",(0,front(0,-.306)-.021,-.306),(.063,.023,.072),ink)
    else:
        for side in (-1,1):
            mouth=[(0,-.213),(.016,-.267),(.086,-.311),(.151,-.242)]
            stroke("Smile",[(side*dx,front(dx,dz)-.022,dz) for dx,dz in mouth],.0178,ink,.87)
    for part in set(bpy.context.scene.objects)-before:
        part.parent=pivot
    pivot.rotation_euler.y=radians(-9 if asking else 8 if sad else -6 if sleepy else -2.8)
    pivot.rotation_euler.x=radians(-9 if asking else 9 if sleepy else 3 if working else -5)
    if pose=="think":
        pivot.rotation_euler.y=radians(10)
        pivot.rotation_euler.x=radians(-11)
    if pose=="read":
        pivot.rotation_euler.x=radians(8)
    if sleepy:
        pivot.location.z-=.059

def head_shape(x, y, z):
    return x*(1-0.06*z), y, z


def kitten(pose):
    caramel = material("Toasted caramel", "F1AD6E", sheen=.26)
    cream = material("Buttercream", "FFF0D8", sheen=.16)
    ginger = material("Cinnamon", "DC9155", sheen=.16)
    ink = material("Cocoa", "472521")
    heel = material("Pink felt", "F4A799", .73, sheen=.14)
    teal = material("Jade ribbon", "229583", .51)
    brass = material("Bell", "F9B644", .24, metal=.55)
    pad = material("Paw pads", "D96565", .46)
    asking = pose in ("ask", "wave")
    working = pose in ("work", "tap", "blink")
    happy = pose in ("done","cheer","stretch")

    # A curled, ringed tail stays clear of the paws at small sizes.
    def tail(x, y, z):
        v = np.arcsin(np.clip(z,-1,1))
        t = np.clip(v/1.82+.5,0,1)
        angle = .95-1.55*t
        cap = np.clip(np.minimum(v+.91,0)+np.maximum(v-.91,0),-.66,.66)*(pi/1.32)
        size = .183+.024*t
        reach = size*np.sin(cap)
        radius = size*np.cos(cap)/np.maximum(.0001,np.cos(v))
        return (.90+.67*(np.cos(angle)-np.cos(.95)) + x*radius*np.cos(angle)+reach*np.sin(angle),
                y*radius, .278+.67*(np.sin(.95)-np.sin(angle))-x*radius*np.sin(angle)+reach*np.cos(angle))
    def rings(x, y, z):
        return np.where(z>1.055, 1, np.where(((z>.48)&(z<.621))|((z>.81)&(z<.945)), 2, 0))
    plush("Curled tail", (0,.22,0), (1,1,1), [caramel,cream,ginger], 12500,
          .043, 11, rings, tail)
    plush("Body", (-.055,.08,.729), (.78,.60,.68), [caramel], 24000, .054, 23, power=.87)
    plush("Bib", (-.06,-.38,.638), (.59,.29,.51), [cream], 16500, .045, 71)
    for side in (-1,1):
        hx = -.062+side*.682
        plush("Hind paw", (hx,-.388,.285), (.265,.284,.251), [cream], 5500,
              .038, 41+side, power=.93, tilt=side*23)
        if not working:
            bead("Soft heel",(hx,-.698,.266),(.095,.031,.082),heel,side*17)
            for i in (-1,0,1):
                bead("Soft toe",(hx+i*.099,-.67,.38-.029*abs(i)-.021*i*side),
                     (.036,.033,.042),heel,side*19+i*16)
    bead("Collar",(-.072,-.12,1.01),(.727,.606,.18),teal)
    stroke("Band",[(-.67,-.42,1),(-.43,-.68,.946),(-.066,-.744,.916),
                    (.315,-.69,.946),(.55,-.427,1)],.083,teal,1)
    bead("Bell",(-.07,-.796,.817),(.136,.12,.14),brass)
    bead("Bell slot",(-.07,-.907,.807),(.034,.018,.035),ink)
    stroke("Bell slit",[(-.07,-.91,.813),(-.07,-.907,.774),(-.07,-.881,.743)],.013,ink)
    for side in (-1,1):
        raised = (asking and side==1) or happy
        px, pz = -.065+side*.379, .518
        if working:
            pz += .107 if (side==1)==(pose=="tap") else -.05
        if raised:
            px = -.065+side*(.995 if pose!="wave" else 1.095)
            pz = 1.036 if pose!="wave" else 1.128
        if pose=="read":
            px,pz=-.065+side*.670,.478
        if pose=="sign":
            px,pz=-.065+side*.52,.628
        if pose=="think" and side==1:
            px,pz=.51,1.014
        if pose=="stretch":
            px,pz=-.065+side*1.108,1.363
        upper = ((px-.06)*.5+side*.284,-.506,.686 if not raised else .782)
        plush("Sleeve", upper, (.237,.23,.343), [caramel], 6400, .036, 92+side,
              tilt=side*(15 if not raised else 54))
        if pose=="stretch":
            plush("Outstretched arm",(side*.927-.065,-.624,1.109),(.188,.191,.389),
                  [caramel],4600,.032,31+side,tilt=side*31)
        if pose=="think" and side==1:
            plush("Bent arm",(.521,-.621,.808),(.211,.189,.32),[caramel],5000,.031,216)
        plush("Mittens",(px,-.733,pz),(.247,.199,.223),[cream],6600,.035,99+side,power=.88)
        if raised:
            bead("Paw",(px,-.954,pz-.038),(.103,.024,.079),pad)
            for dx in (-.108,0,.108):
                bead("Toe",(px+dx,-.925,pz+.101-.22*abs(dx)),(.043,.034,.051),pad)

    face(pose)
    if pose=="cheer":
        for x,z,r,angle in [(-1.26,1.74,.197,.2),(1.269,2.057,.216,-.19),(-1.193,2.336,.101,-.21),(1.38,1.578,.086,.14)]:
            star("Confetti",(x,-.412,z),r,brass,angle)
        for side in (-1,1):
            bead("Sprinkles",(side*1.402,-.486,2.413),(.032,.049,.091),heel,-side*32)
    if pose=="think":
        for x,z,r in [(-1.036,1.478,.054),(-1.206,1.691,.082),(-1.233,1.963,.144)]:
            bead("Idea",(x,-.541,z),(r,r,r),cream)
    if working or pose in ("sign","read"):
        def soft_box(label,place,size,mat):
            bpy.ops.mesh.primitive_cube_add(size=1,location=place)
            obj=bpy.context.object
            obj.name=label
            obj.dimensions=size
            bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
            bevel=obj.modifiers.new("Rounded edges","BEVEL")
            bevel.width=.065
            bevel.segments=6
            obj.data.materials.append(mat)
            return obj
        case=material("Mint enamel","56BEAD",.31,metal=.2)
        if pose=="sign":
            # A small enamel placard with a raised hand-drawn question mark.
            soft_box("Sign rim",(-.061,-.88,.557),(.982,.144,.752),teal)
            soft_box("Sign face",(-.061,-.963,.557),(.898,.09,.663),cream)
            stroke("Question",[(-.186,-1.038,.673),(-.144,-1.038,.755),
                   (-.045,-1.038,.776),(.054,-1.038,.731),(.058,-1.038,.63),
                   (-.019,-1.038,.561),(-.06,-1.038,.506),(-.06,-1.038,.473)],.044,ink,1)
            bead("Period",(-.06,-1.032,.35),(.051,.029,.048),ink)
            return
        if pose=="read":
            # Layered paper and two angled, cloth-bound covers.
            for side in (-1,1):
                for label,y,z,w,h,color in [("Page block",-.792,.564,.599,.569,cream),
                        ("Bookcloth",-.911,.493,.64,.58,case)]:
                    page=soft_box(label,(-.062+side*.302,y,z),(w,.135,h),color)
                    page.rotation_euler.y=radians(-side*10)
                    page.rotation_euler.z=radians(side*15)
            soft_box("Spine",(-.062,-1.013,.448),(.112,.123,.586),teal)
            star("Bookmark",(.285,-1.001,.521),.131,brass,.15)
            return
        soft_box("Laptop base",(-.077,-.941,.196),(1.43,.484,.111),teal)
        cover=soft_box("Laptop",(-.077,-1.18,.405),(1.43,.107,.506),case)
        cover.rotation_euler.x=radians(8)
        star("Enamel star",(-.077,-1.248,.427),.123,brass,.12)


def orient(obj, target):
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat("-Z", "Y").to_euler()


def studio():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = args.samples
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.use_denoising = True
    scene.cycles.seed = 316
    if args.gpu:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        try:
            prefs.compute_device_type = "OPTIX"
            prefs.get_devices()
            if any(d.type == "OPTIX" for d in prefs.devices):
                for d in prefs.devices:
                    d.use = d.type == "OPTIX"
                scene.cycles.device = "GPU"
        except (TypeError, RuntimeError):
            pass
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = args.size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 90
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.world = bpy.data.worlds.new("Cream studio")
    scene.world.use_nodes=True
    world=scene.world.node_tree.nodes.get("Background")
    world.inputs[0].default_value = (.98,.9,.83,1)
    world.inputs[1].default_value = .655
    bpy.ops.object.camera_add(location=(.13,-10,2.95))
    camera = bpy.context.object
    orient(camera,(.064,0,1.52))
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 3.35
    scene.camera=camera
    for xyz, energy, size, color in (
        ((-3.4,-4.2,5.7), 410, 4.2, (1,.90,.8)),
        ((2.9,-3.7,2.6), 156, 4.7, (.88,.94,1)),
        ((1.6,2.3,4.2), 555, 3, (1,.81,.56))):
        bpy.ops.object.light_add(type="AREA",location=xyz)
        source=bpy.context.object
        source.data.shape="DISK"
        source.data.size=size
        source.data.energy=energy
        source.data.color=color
        orient(source,(0,0,1.53))
    return scene


for pose in args.poses:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=studio()
    kitten(pose)
    scene.render.filepath=str((args.out/(pose+".png")).absolute())
    bpy.ops.render.render(write_still=True)
    print("Rendered",pose,flush=True)
