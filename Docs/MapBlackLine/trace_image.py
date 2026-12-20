import json, pathlib, re
import numpy as np
from PIL import Image
from scipy import ndimage, optimize, spatial
from scipy.sparse import lil_matrix
from scipy.sparse.csgraph import dijkstra

folder = pathlib.Path(__file__).parent
image = np.asarray(Image.open(r'C:/Users/user/AppData/Local/Temp/codex-clipboard-6ff49f63-d173-464a-a1c2-0620b38f265b.png').convert('RGB')).astype(float)
red, green, blue = image[..., 0], image[..., 1], image[..., 2]
mask = (red >= green*.94) & (red >= blue*.94) & (red > 65)
mask[:6] = False
mask[:, :6] = False
mask[:, 371:] = False
mask = ndimage.binary_closing(mask, iterations=2)
labels, _ = ndimage.label(mask)
sizes = np.bincount(labels.ravel()); sizes[0] = 0
land = ndimage.binary_fill_holes(labels == sizes.argmax())
border = land & ~ndimage.binary_erosion(land)
yy, xx = np.nonzero(border)
target = np.column_stack((xx, yy))[::2]
distance_image = ndimage.distance_transform_edt(~border)
source = pathlib.Path('Assets/_Project/Editor/MapIslandOutline.cs').read_text(encoding='utf-8-sig')

def controls(block):
    return np.asarray([[float(x), float(y)] for x, y in re.findall(r'new Vector2\(([-.\d]+),([-.\d]+)\)', block)])

def curve(points, samples=8):
    result = []
    for i in range(len(points)):
        a, b, c, d = points[(i-1) % len(points)], points[i], points[(i+1) % len(points)], points[(i+2) % len(points)]
        for j in range(samples):
            t = j / samples
            result.append(.5*(2*b + (-a+c)*t + (2*a-5*b+4*c-d)*t*t + (-a+3*b-3*c+d)*t*t*t))
    return np.asarray(result)

shore = curve(controls(source.split('static readonly Vector2[] ShoreControls = {')[1].split('};')[0]))

def objective(v):
    matrix = np.asarray([[v[0], v[1]], [v[2], v[3]]])
    projected = shore @ matrix.T + v[4:]
    forward = ndimage.map_coordinates(distance_image, [projected[:, 1], projected[:, 0]], order=1, mode='constant', cval=30)
    backward = spatial.cKDTree(projected).query(target)[0]
    return np.mean(np.minimum(forward, 12)**2) + np.mean(np.minimum(backward, 12)**2)

fit = optimize.minimize(objective, [.95, 0, 0, .934, -8, -31], method='Powell',
    bounds=[(.7,1.2),(-.15,.15),(-.15,.15),(.65,1.2),(-60,50),(-80,40)],
    options={'maxiter':80, 'xtol':1e-5, 'ftol':1e-6})
v = fit.x
matrix = np.asarray([[v[0], v[1]], [v[2], v[3]]]); offset = v[4:]
dark = (red < 60) & (green < 60) & (blue < 60)
roi = np.zeros(dark.shape, bool); roi[133:367, 70:324] = True
labels, _ = ndimage.label(dark & roi, structure=np.ones((3,3)))
sizes = np.bincount(labels.ravel()); sizes[0] = 0
skeleton = labels == sizes.argmax()
for _ in range(50):
    changed = False
    for phase in [0, 1]:
        p = np.pad(skeleton, 1)
        neighbors = [p[:-2,1:-1],p[:-2,2:],p[1:-1,2:],p[2:,2:],p[2:,1:-1],p[2:,:-2],p[1:-1,:-2],p[:-2,:-2]]
        count = sum(x.astype(int) for x in neighbors)
        transitions = sum((~neighbors[i] & neighbors[(i+1)%8]).astype(int) for i in range(8))
        if phase == 0:
            extra = ~(neighbors[0]&neighbors[2]&neighbors[4]) & ~(neighbors[2]&neighbors[4]&neighbors[6])
        else:
            extra = ~(neighbors[0]&neighbors[2]&neighbors[6]) & ~(neighbors[0]&neighbors[4]&neighbors[6])
        remove = skeleton & (count >= 2) & (count <= 6) & (transitions == 1) & extra
        if remove.any():
            skeleton[remove] = False; changed = True
    if not changed: break
yy, xx = np.nonzero(skeleton)
points = np.column_stack((xx, yy))
lookup = {tuple(p): i for i, p in enumerate(points)}
graph = lil_matrix((len(points), len(points)))
for i, (x, y) in enumerate(points):
    for dx in [-1,0,1]:
        for dy in [-1,0,1]:
            if dx == dy == 0: continue
            j = lookup.get((x+dx,y+dy))
            if j is not None: graph[i,j] = (dx*dx+dy*dy)**.5
start = np.argmin(np.sum((points-[77,196])**2, axis=1))
end = np.argmin(np.sum((points-[317,139])**2, axis=1))
_, previous = dijkstra(graph.tocsr(), indices=start, return_predecessors=True)
path = [int(end)]
while path[-1] != start:
    next_point = int(previous[path[-1]])
    if next_point < 0: raise RuntimeError('The pen stroke is disconnected.')
    path.append(next_point)
line = points[path[::-1]].astype(float)

def simplify(p, epsilon):
    if len(p) < 3: return p
    a, b = p[0], p[-1]; ab = b-a
    t = np.clip(((p-a)@ab)/max(ab@ab,1e-8),0,1)
    distances = np.linalg.norm(p-(a+t[:,None]*ab),axis=1); i = distances.argmax()
    if distances[i] <= epsilon: return p[[0,-1]]
    return np.vstack((simplify(p[:i+1],epsilon)[:-1],simplify(p[i:],epsilon)))

line = simplify(line, 1.1)
reference = (line-offset) @ np.linalg.inv(matrix).T
world = np.column_stack(((reference[:,0]-215)*.45,25+(215-reference[:,1])*.45))
report = {'affine': matrix.tolist(), 'offset': offset.tolist(), 'fit_rmse_px': float(np.sqrt(fit.fun/2)),
    'black_image_points':line.tolist(),'black_reference_points':reference.tolist(),'black_world_points':world.tolist()}
folder.mkdir(parents=True, exist_ok=True)
(folder/'trace.json').write_text(json.dumps(report, indent=2), encoding='utf8')
print(json.dumps({'fit_rmse_px':report['fit_rmse_px'],'points':len(line),'endpoints_world':world[[0,-1]].tolist(),'black_image_points':line.tolist()},indent=2))
