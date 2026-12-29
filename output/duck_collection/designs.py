"""Costumes on the project's RubberDuck.fbx. Dimensions are in millimetres."""

def cheeks(col='FF9790'):
    for s in (-1,1):
        p,n,*_=bvh.ray_cast((s*63,-198,163),Y,170)
        if p:sphere('Rouge',p,(10,5,1.5),col,orient(n),22)

def leaf(p,d,width,c,facing=-Y,curve=0):
    # Plump, curved spoon-like leaves instead of pointed grass.
    p=V(p);d=V(d);side=d.cross(facing).normalized();up=side.cross(d).normalized()
    verts=[];n=12
    for t in range(13):
        a=pi*t/12;u=(1-cos(a))/2
        center=p+d*u+up*curve*u*u
        w=width*(.012+sin(a)*(.55+u*.8))
        for j in range(n):
            verts.append(center+side*w*cos(tau*j/n)+up*w*.52*sin(tau*j/n))
    return geo('Leaf',verts,bridge(13,n)+[tuple(range(n)),tuple(range(12*n,13*n))],c)

def blossom(p,normal,r,col='FFF9EC',seeds='FFB424',count=5):
    R=orient(normal);p=V(p)
    for j in range(count):
        Q=R@rot(0,0,j*360/count+18)
        sphere('Blossom',p+Q@V((r*.59,0,0)),(r*.5,r*.378,r*.225),col,Q@rot(0,-10),20)
    sphere('Pollen',p+R@Z*r*.15,(r*.344,r*.344,r*.29),seeds,R,22)

def Coconut():
    # Tuck the lower part of the original white duck inside the fruit.
    cap=duck('FFFDF5',scale=.96)
    cheeks('FFAF95')
    for obj in collection.objects:
        if obj.type!='MESH':continue
        if 'Rouge' in obj.name:obj.data.transform(M.Scale(.96,4))
        for v in obj.data.vertices:
            t=max(0,min(1,(129-v.co.z)/68))
            t=t*t*(3-2*t)
            v.co.y-=51-47*t
            v.co.z-=9-15*t
            v.co.x*=1-.23*t
    sphere('Downy chest',(0,-71,89),(79,53,63),'FFFDF5',n=40)
    center=V((0,0,140))
    # A hollow spherical shell swept around the round face opening.
    n=96;rows=42;vs=[]
    for j in range(rows+5):
        angle=.64+(pi-.65)*min(j,rows-1)/(rows-1)
        xz=145*sin(angle);y=-145*cos(angle)
        if j>=rows:
            xz,y=[(88,-116),(85,-118),(78,-116),(75,-111),(76,-101)][j-rows]
        for i in range(n):
            a=i*tau/n
            p=V((xz*cos(a),y,xz*sin(a)))
            if j<rows:
                omega=sin(7*a+2*angle)*.9+sin(23*a+angle)*.75+sin(11*angle-5*a)
                p+=p.normalized()*omega
            p.z=max(-140,p.z*1.04)
            vs.append(center+p)
    fs=bridge(rows,n)+[tuple(range((rows-1)*n,rows*n))]
    for k in range(5):
        i1=0 if k==0 else rows+k-1;i2=rows+k
        for i in range(n):
            a=i1*n+i;b=i1*n+(i+1)%n
            fs.append((a,b,i2*n+(i+1)%n,i2*n+i))
    husk=geo('Round coconut • face opening',vs,fs,'844523D')
    for c in ['794020D','94522AD','B87340D','FFF2CED','FFF9E7D']:husk.data.materials.append(mat(c))
    for p in husk.data.polygons:
        if p.index>(rows-1)*n:p.material_index=[2,3,4,5,4][(p.index-(rows-1)*n-1)//n]
        elif p.index<(rows-1)*n:p.material_index=[1,0,2,0,0,2,1,0,1,0,0,2,0][(p.index%n)%13]
    # Short tapered husk fibres running pole-to-pole, excluding the cut.
    for j in range(145):
        a=rng.random()*tau;phi=rng.uniform(.3,2.75)
        length=rng.uniform(.08,.45)
        path=[]
        for i in range(7):
            u=phi+length*i/6;v=a+.026*sin(2*u+a)
            p=V((145*cos(v)*sin(u),145*sin(v)*sin(u),151*cos(u)))
            path.append(center+p)
        if any(p.y<-107 or p.z<10 for p in path):continue
        tube('Husk fibre',path,[.2,.8,1.2,1.5,1.1,.7,.1],rng.choice(['693618D','AB6636D','C7874CD']),5)
    for u,v in [(-.56,.12),(-.36,.02),(-.34,.25)]:
        nrm=V((1,u,v)).normalized();p=center+nrm*145
        sphere('Pore',p,(12,11,3),'B36B36D',orient(nrm))
        sphere('Pore centre',p+nrm*2,(8,8,3),'431F18D',orient(nrm))
    tube('Stem',[(0,0,280),(4,4,306),(0,0,334)],[13,10,8],'775930D',16)
    for j,d in enumerate([(62,-12,-13),(-44,-22,-7),(19,50,-16)]):
        leaf((0,0,298),d,17,['659643','91BC49','418546'][j],Z,-4)

def Grass():
    duck('8BD478','FFAD32','F57A20')
    cheeks('FFAD85')
    p=(2,-42,247)
    leaf(p,(-40,4,33),12,'4BAD5B',curve=4)
    leaf(p,(4,12,54),13,'56B956',curve=-11)
    leaf(p,(35,-6,26),12,'B9E24A',curve=6)
    for s in (-1,1):
        for j in [-1,0,1]:
            pt,n,*_=bvh.ray_cast((s*160,18+j*13,91-3*abs(j)),(-s,0,0),120)
            sphere('Wing fleck',pt,(4,7,1.3),'CDF193',orient(n)@rot(0,0,-24*s),12)
    for i in range(3):
        leaf((7,72,126),(-23+18*i,24+7*i,31-i*5),9,['4FAC57','75C85B','B3E360'][i],Z,4)

def Flower():
    duck('FFB5BE','FFAD38','EE7F28')
    cheeks('FA7984')
    p=V((41,-76,247))
    leaf(p,(47,1,-3),13,'67B77F',-Y)
    leaf(p,(21,18,37),11,'91D477',-Y)
    blossom(p,(.3,-.79,.62),35,'FFF5F0')
    for s in [-1,1]:
        p,n,*_=bvh.ray_cast((s*180,21,89),(-s,0,0),130)
        blossom(p,n,15,'FFF2DF')
        p,n,*_=bvh.ray_cast((s*180,47,101),(-s,0,0),130)
        blossom(p,n,9,'FF7985','FFDF84')

def Stone():
    # Water-worn granite with softly broken planes, moss cushions and crystal flecks.
    granite=['7B7E7CD','96968ED','5C6263D','B0A99BD','707779D']
    moss=['536E42D','748940D','99AD50D','637D40D']
    def boulder(p,size,c,seed):
        R=rot(seed*27,seed*11,seed*16)
        bm=bmesh.new()
        bmesh.ops.create_icosphere(bm,subdivisions=3,radius=1)
        for v in bm.verts:
            x,y,z=v.co
            v.co*=1+.064*sin(5*x+seed)*cos(4*y+seed)+.045*sin(7*z+seed)
        me=bpy.data.meshes.new('Tumbled stone');bm.to_mesh(me);bm.free()
        me.transform(M.Translation(p)@M.Diagonal((*size,1))@R.to_4x4())
        return add('Tumbled stone',me,c)
    o=duck('868985D','BD9266D','957047D')
    mod=o.modifiers.new('Tumbled planes','DECIMATE');mod.ratio=.135
    bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
    for c in ['7B807DD','91948DD','83867ED']:o.data.materials.append(mat(c))
    for poly in o.data.polygons:
        if poly.material_index!=0:continue
        x,y,z=poly.center
        shade=sin(x*.12+sin(z*.18)+y*.057)+cos(z*.129+sin(y*.084))+sin((y-z)*.072+x*.034)
        if shade<-1.54:poly.material_index=3
        elif shade>1.4:poly.material_index=4
        elif shade<-.58:poly.material_index=5
    for v in o.data.vertices:
        x,y,z=v.co
        if y<-81 and z>117:continue
        v.co+=v.normal*(sin(.07*x+.053*z)*1.2+sin(y*.078+z*.04)*1.45)*min(1,max(0,z/20))
    for s in (-1,1):
        boulder((s*102,11,87),(30,49,36),granite[4],5)
        boulder((s*105,49,85),(24,33,26),granite[0],4)
        boulder((s*110,-17,72),(19,27,19),granite[1],1)
        for j in range(9):
            a=pi*j/10
            boulder((s*(94+15*sin(a)),24+33*cos(a),110+10*sin(a)+5*cos(6*a)),(rng.uniform(9,18),16,9),rng.choice(moss),j)
        for j in range(13):
            p,n,*_=bvh.ray_cast((s*171,rng.uniform(-84,41),rng.uniform(44,112)),(-s,0,0),170)
            if p:
                r=rng.uniform(1.7,4.6)
                sphere('Feldspar',p,(r,1.25*r,1.1),rng.choice(granite),orient(n),10)
        for j in range(3):
            p,n,*_=bvh.ray_cast((s*(57+j*6),-200,166-j*3),Y,185)
            if p:sphere('Freckle',p,(3,3,1.5),granite[2],orient(n),12)
    # Rock crest and soft ground cover sloping to one side.
    for j in range(18):
        a=4*j/18-.46
        point=V((54*cos(a),-41+45*sin(a),240))
        point,n,*_=bvh.ray_cast(point+Z*75,-Z,142)
        if point:boulder(point+n*2,(rng.uniform(9,19),14,rng.uniform(8,17)),rng.choice(moss),j)
    boulder((-13,-32,248),(43,40,28),granite[4],4)
    boulder((26,-29,241),(34,38,24),granite[1],7)
    boulder((6,-63,246),(24,21,15),granite[0],8)
    for j in range(9):
        boulder((-30+j*6,-45+6*sin(j),267+5*cos(j*.31)),(11,9,6),rng.choice(moss),j)
    leaf((-16,-32,266),(-27,0,25),9,'82974CD')
    leaf((-16,-32,266),(16,6,15),7,'A9BB69D')

def Magnet():
    duck('FFDA4A')
    # The two U's follow the wing planes, with the poles facing forwards.
    for s in (-1,1):
        p=V((112*s,20,86));Q=rot(12,0,0)
        # Solid square-section horseshoes with rounded corners.
        for j in [-1,1]:
            pts=[]
            for i in range(15):
                a=(i/14)*pi/2
                pts.append((36*cos(a),j*36*sin(a)))
            pts.extend([(-28,36*j),(-42,36*j)])
            vs=[]
            for i,(y,z) in enumerate(pts):
                a=min(i,14)*pi/28
                u=Q@V((0,cos(a),j*sin(a)))
                for k in range(16):
                    b=tau*k/16
                    def power(t):return (1 if t>0 else -1)*abs(t)**.47
                    vs.append(p+Q@V((0,y,z))+X*power(sin(b))*14+u*power(cos(b))*15)
            geo('Magnetic wing',vs,bridge(len(pts),16)+[tuple(range(16)),tuple(range(len(vs)-16,len(vs)))],
                'EF3546' if j>0 else '2464C6')
            block('Steel pole',p+Q@V((0,-54,36*j)),(29,24,31),chrome,4,Q)
            pc=p+Q@V((s*14,-18,j*36))
            block('Polarity',pc,(2.8,14,3.6),white,1,Q)
            if j>0:block('Polarity',pc,(2.8,3.6,14),white,1,Q)

def Jet():
    duck('F6C94A')
    slate='354350M';edge='8295A1M';carbon='202632'
    # Fitted pilot goggles, sitting on the original eye centres.
    ring('Strap',(0,-48,184),80,8,carbon,oval=1.025,n=64)
    for s in (-1,1):
        R=rot(84,0,s*35);p=V((s*48,-112,185))
        disk('Cushion',p,36,17,carbon,R,5,40)
        disk('Chrome rim',p+R@Z*8,32,10,edge,R,3,40)
        disk('Gasket',p+R@Z*13,29,5,slate,R,2)
        sphere('Smoked lens',p+R@Z*15,(27,27,10),'20384AM',R,n=32)
        sphere('Lens reflection',p+R@V((-7,9,24)),(10,3,1.05),'9CC4DA',R@rot(-8,-8,32),18)
        sphere('Glint',p+R@V((5,14,23)),(3,3,1),'EAF6FC',R)
        P=V((110*s,0,110));Q=rot(-90)
        block('Armature',(82*s,44,106),(34,102,37),slate,7)
        lathe('Jet nacelle',P,[(-53,28),(-42,35),(-25,36),(64,36),(81,34),(102,27)],'798A94M',Q)
        for y,r,d,c in [(-48,35,14,slate),(-55,30,5,edge),(-58,26,3,carbon),(-30,36.7,6,'EB9D32'),
                        (66,36,9,slate),(88,32,9,edge),(102,27,20,slate),
                        (114,26,6,chrome),(126,25,19,slate),(138,23,10,edge),(144,19,3,carbon)]:
            disk('Turbine',P+Y*y,r,d,c,Q,b=2)
        for i in range(9):
            a=tau*i/9
            block('Fan',P+V((15*cos(a),-60,15*sin(a))),(18,4,4),edge,1.2,rot(0,17-i*40))
        sphere('Hub',P-Y*61,(9,8,9),chrome)
        for i in range(3):block('Intake',P+V((36*s,23-i*12,0)),(2,5,21),slate,.9,rot(23))
        block('Winglet',(109*s,68,150),(8,57,39),slate,3,rot(-28))
    tube('Nose bridge',[(-24,-131,190),(-13,-137,195),(0,-139,196),(13,-137,195),(24,-131,190)],6,slate)

def Steel():
    # A continuous polished casting. One dark steel body, polished bill and flush wing studs.
    duck('8796A1S','62707CS','3F4B57S')
    for s in (-1,1):
        for y,z in [(-21,92),(12,64),(53,92)]:
            p,n,*_=bvh.ray_cast((s*170,y,z),(-s,0,0),150)
            if p:
                R=orient(n)
                disk('Countersink',p,7,2,'485967S',R,.7,20)
                sphere('Steel rivet',p+n,(5.6,5.6,2.1),'BECCD3S',R,16)

def Chef():
    duck()
    # Pleated white toque. No pan, food or scarf.
    p=V((0,-43,230))
    lathe('Toque',p,[(0,53),(3,59),(8,60),(29,58),(59,72),(74,70)],'FFF8EB')
    ring('Hat band',p+Z*11,59,3,'F1E7D9')
    for i in range(9):
        a=i*tau/9
        sphere('Toque pleat',p+V((54*cos(a),54*sin(a),65)),(30,29,31+4*sin(a)),white,rot(0,0,i*40),24)
    sphere('Hat crown',p+Z*76,(63,63,30),white,n=24)
    # Slotted spatula tucked under the wing with an oiled wood grip.
    P=V((117,-89,160));Q=rot(32,4,28)
    def spat(name,z,w,h,d,c,b=2,x=0):
        block(name,P+Q@V((x,0,z)),(w,d,h),c,b,Q)
    spat('Grip',-89,20,95,14,'985333',5)
    for z in [-119,-55]:sphere('Rivet',P+Q@V((0,-7,z)),(2.6,1,2.6),chrome,Q)
    spat('Ferrule',-42,20,12,14,chrome,3)
    spat('Stem',-15,10,50,6,chrome,2)
    spat('Shoulder',10,54,15,6,chrome)
    for x in [-22.5,-7.5,7.5,22.5]:spat('Blade',36,9.2,42,6,chrome,1,x)
    spat('Edge',61,54,12,6,chrome)

def Singer():
    duck('DEC6FF','FFAC52','F98647')
    cheeks('FE93B3')
    # Reserve the original swatches. Other ducks address the shared atlas by index.
    for key in ('EDB975M','FCFCFF','8F66CA','E293DC','FDF4FE','B598F2','41C1BDM','724498','8B75A6M'):
        mat(key)
    black='202632';rim='354350M';gold='EDB975M'
    # Soft studio headphones, with a single thin stainless band and padded cups.
    arc=[V((89*sin(a),-45,184+81*cos(a))) for a in np.linspace(-1.58,1.58,45)]
    for dy in (-5,0,5):
        tube('Headband',[p+Y*dy for p in arc],5.4,black,12)
    tube('Headband edge',[p-Y*9 for p in arc],2,chrome)
    for s in (-1,1):
        R=rot(0,90*s,-6*s)
        p=V((s*76,-46,183))
        disk('Ear pad',p,33,19,black,R,8,40)
        disk('Earcup',p+R@Z*13,29,17,rim,R,6,40)
        disk('Inset',p+R@Z*22,23,4,black,R,1.9,40)
        ring('Accent ring',p+R@Z*23,22,1.5,gold,R)
        disk('Accent',p+R@Z*24,8,2,gold,R,.8)
    # A small stage microphone angled in toward the bill, held by the right wing.
    p=V((88,-127,105));R=rot(16,-31,0)
    tube('Mic grip',[(97,-39,74),(109,-64,70),p-R@Z*38],6.8,black)
    disk('Microphone',p-R@Z*8,11,85,black,R,b=3)
    disk('Base trim',p-R@Z*43,11.6,5,gold,R)
    disk('Collar',p+R@Z*28,13,12,rim,R,b=3)
    disk('Accent ring',p+R@Z*23,13.6,4,gold,R)
    center=p+R@Z*47
    sphere('Grille',center,(22,22,24),chrome,R,n=32)
    for j in range(-4,5):
        ring('Grille mesh',center+R@Z*(5*j),22*sqrt(1-(j*5/24)**2),1.7 if j==0 else .7,rim if j==0 else '8295A1M',R,n=28)
    for i in range(8):
        Q=R@rot(0,0,i*22.5)
        tube('Grille wires',[center+Q@V((22*cos(a),0,24*sin(a))) for a in np.linspace(0,tau,29)],.53,'8295A1M',6)



def Moonwalk():
    # Costume adapted to a duck from the supplied stage photo.
    coat='161721';lapel='2E303D';pants='191924D';sparkle='626677M'
    o=duck('FFDA52')
    me=o.data
    for c in [coat,'FFFEF5D',pants]:me.materials.append(mat(c))
    for poly in me.polygons:
        x,y,z=poly.center
        if poly.material_index or z>136 or (y>60 and z>126):continue
        poly.material_index=5 if z<43 else 4 if y<-53 and abs(x)<29+.23*(z-45) else 3
    # Cut lapels with their seam fitted to the existing duck surface.
    def surface(x,z):
        p,n,*_=bvh.ray_cast((x,-235,z),Y,380)
        return p,n
    def tailor(x,z,t):
        p,n=surface(x,z)
        return p+n*t if p else V((x,-90,z))
    for s in [-1,1]:
        pairs=[(30,34,44),(32,42,56),(35,53,75),(39,65,98),(41,56,104),(43,69,109),(46,58,125),(43,48,130)]
        vs=[]
        for a,b,z in pairs:
            for j in range(6):vs.append(tailor(s*(a+(b-a)*j/5),z,4+2*sin(j*pi/5)))
        fs=[(6*k+j,6*k+j+1,6*k+j+7,6*k+j+6) for k in range(len(pairs)-1) for j in range(5)]
        panel=geo('Satin lapel',vs,fs,lapel)
        mod=panel.modifiers.new('Tailored edge','SOLIDIFY');mod.thickness=1.8;mod.offset=0
        tube('Satin piping',[vs[k*6] for k in range(len(pairs))],1.55,'515260M')
        for z in [56,71]:sphere('Button',tailor(s*43,z,3),(3.5,3,3.5),sparkle)
        for j in range(62):
            y=rng.uniform(-74,68);z=rng.uniform(57,126)
            p,n,*_=bvh.ray_cast((s*190,y,z),(-s,0,0),180)
            if p and abs(p.x)>72:
                r=rng.uniform(1.2,2.5)
                sphere('Sequin',p,(r,r,1),rng.choice([lapel,sparkle,'ADBAD0M']),orient(n),8)
    # Keep the two retired shoe swatches reserved for the shared atlas.
    mat('B99964M');mat('0C1018')
    # Wide ivory snap brim, pinched crown, black grosgrain band.
    p=V((1,-46,223));Q=rot(-6,-9,-3)
    n=72
    def hat(name,rows,col):
        vs=[]
        for r,h,pinch in rows:
            for j in range(n):
                a=j*tau/n
                d=1-pinch*(max(0,-sin(a))**3)*sin(2*a)**2
                v=V((d*r*cos(a),d*r*1.06*sin(a),h+max(0,(r-70)*.23)*(cos(2*a)+.4)))
                vs.append(p+Q@v)
        geo(name,vs,bridge(len(rows),n)+[tuple(range(n)),tuple(range(len(vs)-n,len(vs)))],col)
    hat('Fedora brim',[(61,0,0),(104,1,0),(108,2,0),(108,5,0),(103,6,0),(66,7,0)],'FFFDF2')
    hat('Pinched crown',[(69,3,0),(70,12,0),(67,29,.04),(64,52,.18),(60,59,.17),(53,61,.11),(47,57,.08),(38,47,.02),(25,43,0)],'F4F1E9')
    hat('Black hatband',[(70.8,8,0),(71.5,11,0),(68.8,28,.04),(68,30,.04)],'161621D')
    for s in [-1,1]:
        sphere('Hat ribbon',p+Q@V((70,s*12,19)),(5,15,8),'232430',Q)
