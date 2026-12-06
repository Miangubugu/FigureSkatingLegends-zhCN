from PIL import Image,ImageDraw
from pathlib import Path
import math
art={
 'XP':'3,7 9,17;9,7 3,17;12,17 12,7 17,7 20,9 20,11 17,13 12,13',
 'key':'@4,3,14,13;12,12 20,20;15,15 18,12;17,17 20,14',
 'key2':'@3,3,13,13;11,11 20,20;15,15 19,11;17,17 20,14;6,8 10,8',
 'lock':'5,10 19,10 19,20 5,20 5,10;8,10 8,7 9,5 11,4 13,4 15,5 16,7 16,10;12,14 12,16',
 'task-6':'7,5 5,5 5,21 19,21 19,5 16,5;9,3 15,3 15,7 9,7 9,3;8,14 11,17 16,11',
 'male':'@3,9,15,21;13,11 20,4;15,4 20,4 20,9',
 'female':'@6,3,18,15;12,15 12,22;8,18 16,18',
 'skins':'@8,3,16,11;3,21 4,17 7,14 10,13 12,15 14,13 17,14 20,17 21,21',
 'hair':'4,14 4,10 5,7 8,4 13,3 17,5 20,9 20,18 18,20;4,15 7,13 10,9 10,13 14,11 16,8 18,13;8,16 9,18 12,20 15,18 16,16',
 'shirt':'3,7 8,4 10,5 12,6 14,5 16,4 21,7 18,12 16,11 16,20 8,20 8,11 6,12 3,7',
 'pants':'6,4 18,4 19,21 14,21 12,12 10,21 5,21 6,4;6,7 18,7',
 'skates':'5,5 11,5 12,11 15,13 19,13 21,15 21,17 5,17 5,5;7,17 7,20;16,17 16,20;3,20 18,20 21,19;9,8 12,8;9,10 12,10',
 'texture':'4,4 20,4 20,20 4,20 4,4;4,10 10,4;4,16 16,4;6,20 20,6;12,20 20,12',
 'trail':'3,19 9,18 14,16 18,13 20,9;4,14 9,14 13,13 16,11;17,5 19,6 20,8 21,6 23,5 21,4 20,2 19,4 17,5',
 'propsIcon':'3,9 6,8 10,9 12,10 14,9 18,8 21,9 20,14 17,16 14,15 12,13 10,15 7,16 4,14 3,9;6,11 9,12;15,12 18,11',
 'note':'8,17 8,6 19,4 19,15;8,9 19,7;@3,15,8,20;@14,13,19,18',
 'rink':'6,6 18,6 21,9 21,16 18,19 6,19 3,16 3,9 6,6;12,6 12,19;@9,10,15,15',
 'records':'4,4 20,4 20,20 4,20 4,4;8,16 8,13;12,16 12,10;16,16 16,7',
 'ticket':'3,6 21,6 21,10 19,12 21,14 21,18 3,18 3,14 5,12 3,10 3,6;15,8 15,10;15,13 15,16',
 'video':'3,5 21,5 21,19 3,19 3,5;10,9 15,12 10,15 10,9',
 'Checkmark':'4,12 10,18 20,6',
 'Dropdown Arrow':'5,9 12,16 19,9',
 'skirtIcon':'8,4 16,4 17,10 21,20 3,20 7,10 8,4;7,8 17,8;10,10 8,18;14,10 16,18',
 'dice':'3,7 12,3 21,7 21,17 12,21 3,17 3,7;3,7 12,11 21,7;12,11 12,21;7,11 7,12;8,15 8,16;16,13 16,14',
 'cloud':'6,17 4,16 3,14 4,11 7,10 8,7 10,5 14,5 17,7 18,10 20,11 21,13 21,15 19,17 6,17',
}
size=64;slots=8;scale=8
atlas=Image.new('RGBA',(slots*size,math.ceil(len(art)/slots)*size))
for i,(n,paths) in enumerate(art.items()):
 im=Image.new('RGBA',(24*scale,24*scale));d=ImageDraw.Draw(im)
 col=(234,244,241,255)
 if n in ['XP','key','key2','ticket']:col=(242,207,143,255)
 if n in ['female','male','Checkmark']:col=(156,226,211,255)
 for path in paths.split(';'):
  if path.startswith('@'):
   pts=[round(float(k)*scale) for k in path[1:].split(',')];d.ellipse(pts,outline=col,width=round(1.6*scale));continue
  pts=[tuple(round(float(k)*scale) for k in xy.split(',')) for xy in path.split()]
  radius=.78*scale
  d.line(pts,fill=col,width=round(1.65*scale),joint='curve')
  for x,y in pts:d.ellipse((x-radius,y-radius,x+radius,y+radius),fill=col)
 atlas.paste(im.resize((size,size),Image.Resampling.LANCZOS),(size*(i%slots),size*(i//slots)))
out = Path(__file__).parent / 'generated' / 'surface-icons.png'
out.parent.mkdir(exist_ok=True)
atlas.save(out)
print(','.join('"'+n+'"' for n in art))
