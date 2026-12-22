import json, pathlib, re
import numpy as np
from scipy import spatial

folder=pathlib.Path(__file__).parent
trace=json.loads((folder/'trace.json').read_text())
source=pathlib.Path('Assets/_Project/Editor/MapIslandOutline.cs').read_text(encoding='utf-8-sig')
block=source.split('static readonly Vector2[] Paving = MakeCurve(new[]{')[1].split('});')[0]
controls=np.asarray([[float(x),float(y)] for x,y in re.findall(r'new Vector2\(([-.\d]+),([-.\d]+)\)',block)])
curve=[]
for i in range(len(controls)):
    a,b,c,d=controls[(i-1)%len(controls)],controls[i],controls[(i+1)%len(controls)],controls[(i+2)%len(controls)]
    for j in range(4):
        t=j/4
        pixel=.5*(2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t)
        curve.append([(pixel[0]-215)*.45,25+(215-pixel[1])*.45])
curve=np.asarray(curve)
try:
    from shapely.geometry import Polygon
    polygon=Polygon(curve).buffer(-2,join_style=1)
    if polygon.geom_type!='Polygon': raise RuntimeError('The existing inset has multiple islands')
    inset=np.asarray(polygon.exterior.coords[:-1])
    method='polygon inset'
except ImportError:
    def signed(p):
        a=curve;b=np.roll(curve,-1,axis=0);edge=b-a
        t=np.clip(np.sum((p-a)*edge,axis=1)/np.sum(edge*edge,axis=1),0,1)
        d=np.min(np.linalg.norm(p-(a+t[:,None]*edge),axis=1))
        hit=((a[:,1]>p[1])!=(b[:,1]>p[1])) & (p[0]<(b[:,0]-a[:,0])*(p[1]-a[:,1])/(b[:,1]-a[:,1]+1e-30)+a[:,0])
        return -d if np.count_nonzero(hit)%2 else d
    inset=[]
    for p in curve:
        gradient=np.asarray([signed(p+[.02,0])-signed(p-[.02,0]),signed(p+[0,.02])-signed(p-[0,.02])])
        inset.append(p-gradient/max(np.linalg.norm(gradient),1e-9)*2)
    inset=np.asarray(inset);method='normal inset'
area=np.sum(inset[:,0]*np.roll(inset[:,1],-1)-inset[:,1]*np.roll(inset[:,0],-1))
if area>0:inset=inset[::-1]
north=int(np.argmax(inset[:,1]));inset=np.roll(inset,-north,axis=0)
line=np.asarray(trace['black_world_points'])[::-1]
right=int(np.argmin(np.sum((inset-line[0])**2,axis=1)))
left=int(np.argmin(np.sum((inset-line[-1])**2,axis=1)))
# Join above the pen endpoints along the same screen column, avoiding a lateral notch.
reference=np.column_stack((inset[:,0]/.45+215,215-(inset[:,1]-25)/.45))
projection=reference@np.asarray(trace['affine']).T+np.asarray(trace['offset'])
ink=np.asarray(trace['black_image_points'])
for side,endpoint in [('right',ink[-1]),('left',ink[0])]:
    if side=='right':continue
    indices=np.arange(len(inset))
    candidates=indices[(projection[:,1]<endpoint[1]-6)&((indices<=right) if side=='right' else (indices>=left))]
    candidates=candidates[np.abs(projection[candidates,0]-endpoint[0])<(8.5 if side=='right' else 6)]
    if len(candidates):
        scores=np.abs(projection[candidates,0]-endpoint[0])+.4*(endpoint[1]-projection[candidates,1])
        best=int(candidates[np.argmin(scores)])
        if abs(projection[best,0]-endpoint[0])<(8.5 if side=='right' else 6):
            if side=='right':right=best
            else:left=best
if right>=left:raise RuntimeError('Contour endpoints do not follow the existing north-right-south-left winding')
def unit(v):return v/max(np.linalg.norm(v),1e-9)
def bridge(a,tangent_a,b,tangent_b):
    distance=np.linalg.norm(b-a);c=a+unit(tangent_a)*distance*.3;d=b-unit(tangent_b)*distance*.3
    return np.asarray([(1-t)**3*a+3*(1-t)**2*t*c+3*(1-t)*t*t*d+t**3*b for t in np.linspace(0,1,8)[1:]])
join_right=max(1,right-2);join_left=min(len(inset)-2,left+1)
right_bridge=bridge(inset[join_right],inset[join_right]-inset[join_right-1],line[0],line[1]-line[0])
left_bridge=bridge(line[-1],line[-1]-line[-2],inset[join_left],inset[join_left+1]-inset[join_left])
outline=np.vstack((inset[:join_right+1],right_bridge,line[1:],left_bridge,inset[join_left+1:]))
# Remove zero-length edges so triangulation is stable.
keep=np.linalg.norm(outline-np.roll(outline,1,axis=0),axis=1)>.015
outline=outline[keep]
def cross(a,b):return a[0]*b[1]-a[1]*b[0]
def polygon_area(p):return abs(np.sum(p[:,0]*np.roll(p[:,1],-1)-p[:,1]*np.roll(p[:,0],-1)))
# A small inward offset can fold at a concave hand-drawn corner; discard only the smaller loop.
for attempt in range(20):
    fixed=False
    for i in range(len(outline)):
        a=outline[i];edge=outline[(i+1)%len(outline)]-a
        for j in range(i+2,len(outline)):
            if i==0 and j==len(outline)-1:continue
            c=outline[j];other=outline[(j+1)%len(outline)]-c;den=cross(edge,other)
            if abs(den)<1e-9:continue
            t=cross(c-a,other)/den;u=cross(c-a,edge)/den
            if 1e-6<t<1-1e-6 and 1e-6<u<1-1e-6:
                point=a+t*edge
                loop_a=np.vstack((point,outline[i+1:j+1]))
                loop_b=np.vstack((point,outline[j+1:],outline[:i+1]))
                outline=loop_a if polygon_area(loop_a)>polygon_area(loop_b) else loop_b
                fixed=True;break
        if fixed:break
    if not fixed:break
try:
    from shapely.geometry import Polygon
    polygon=Polygon(outline)
    if not polygon.is_valid:
        polygon=polygon.buffer(0)
        if polygon.geom_type!='Polygon':raise RuntimeError('Traced boundary has multiple pieces')
        outline=np.asarray(polygon.exterior.coords[:-1])
except ImportError:pass
(folder/'outline.json').write_text(json.dumps({'points':[{'x':float(p[0]),'y':float(p[1])} for p in outline]},indent=2),encoding='utf8')
print(json.dumps({'method':method,'outline_points':len(outline),'right_join_gap_m':float(np.linalg.norm(inset[right]-line[0])),'left_join_gap_m':float(np.linalg.norm(inset[left]-line[-1])),'bounds':[outline.min(axis=0).tolist(),outline.max(axis=0).tolist()]},indent=2))
