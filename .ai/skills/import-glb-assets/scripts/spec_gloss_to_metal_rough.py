"""Rewrites a GLB's specular/glossiness materials as metallic/roughness ones; animations go.

  python3 -I spec_gloss_to_metal_rough.py IN.glb OUT.glb        needs Pillow and numpy

Blender 5 no longer reads KHR_materials_pbrSpecularGlossiness (common in Sketchfab downloads) and shows
such a model grey. The diffuse map becomes the base colour, glossiness (alpha) the roughness; metal is 0.
"""
import json,struct,sys,io
from PIL import Image
import numpy as np
src,dst=sys.argv[1:3]; b=open(src,'rb').read(); n=struct.unpack('<I',b[12:16])[0]; g=json.loads(b[20:20+n]); o=20+n; bn=struct.unpack('<I',b[o:o+4])[0]; B=bytearray(b[o+8:o+8+bn])
def img(t):
    v=g['bufferViews'][g['images'][g['textures'][t]['source']]['bufferView']]; s=v.get('byteOffset',0); return Image.open(io.BytesIO(B[s:s+v['byteLength']]))
def add(im):
    f=io.BytesIO(); im.save(f,'PNG'); d=f.getvalue()
    while len(B)%4: B.append(0)
    g['bufferViews'].append({'buffer':0,'byteOffset':len(B),'byteLength':len(d)}); B.extend(d); g['images'].append({'bufferView':len(g['bufferViews'])-1,'mimeType':'image/png'}); g['textures'].append({'source':len(g['images'])-1}); return len(g['textures'])-1
for m in g['materials']:
    e=m.pop('extensions')['KHR_materials_pbrSpecularGlossiness']; p={'baseColorFactor':e.get('diffuseFactor',[1,1,1,1]),'metallicFactor':0,'roughnessFactor':1-e.get('glossinessFactor',1)}
    d=img(e['diffuseTexture']['index']); p['baseColorTexture']=e['diffuseTexture']
    al=np.asarray(d.convert('RGBA'))[...,3]; line=[m['name'],m.get('alphaMode'),d.size,d.mode,'alpha<128: %.2f'%(al<128).mean(),'factor',p['baseColorFactor'],'gloss',e.get('glossinessFactor')]
    if 'specularGlossinessTexture' in e:
        a=np.asarray(img(e['specularGlossinessTexture']['index']).convert('RGBA')); G=a[...,3]*e.get('glossinessFactor',1); z=np.zeros_like(G)
        p['metallicRoughnessTexture']={'index':add(Image.fromarray(np.dstack([z,255-G,z]).astype('uint8')))}; p['metallicFactor']=1; p['roughnessFactor']=1; line+=['gloss mean',round(G.mean()/255,2)]
    m['pbrMetallicRoughness']=p; print(*line)
for k in('extensionsUsed','extensionsRequired'): g[k]=[x for x in g.get(k,[]) if 'Specular' not in x]; g[k] or g.pop(k)
g.pop('animations',None); g['buffers'][0]['byteLength']=len(B)
while len(B)%4: B.append(0)
j=json.dumps(g).encode(); j+=b' '*(-len(j)%4)
open(dst,'wb').write(struct.pack('<III',0x46546C67,2,28+len(j)+len(B))+struct.pack('<II',len(j),0x4E4F534A)+j+struct.pack('<II',len(B),0x4E4942)+B)
