from check import *
import json,re,hashlib
prefix=Path('app')
D=json.loads((prefix/'voice/voices.json').read_text('utf8'))
names=dict(detail='查看详情',expedition='委托完成',get='获得角色',home='返回港区',login='登录问候',mail='收到邮件',mission_complete='任务完成',profile='自我介绍',propose='誓约',task='任务提醒',touch_1='普通触摸',touch_2='特殊互动',touch_head='摸头',upgrade='强化成功',hp='遇险',lose='失利',mvp='胜利',skill='技能',warcry='出发',present_like='收到礼物')
for i,s in enumerate(['失望','陌生','友好','喜欢','爱'],1):names['feeling'+str(i)]=s
for i in range(1,6):names['main_'+str(i)]='主界面 · '+str(i)
labels={'':'原装','1':'白伞','2':'红绸','8':'花嫁'}
def info(token):
 if token in names:return names[token],''
 base,variant=token.rsplit('_',1)
 return names[base],variant
rows=[]
for token,o in D.items():
 name,skin=info(token)
 rows.append('\t'.join([token,o['path'],o['group'],str(o['ms']),name,skin or '0']))
(prefix/'voices.tsv').write_text('\n'.join(rows),'utf-8')
actions=dict(attack='出击',attack_left='向左出击',dance='跳舞',dead='退场',motou='摸头',move='前进',move_left='向左移动',normal='日常待机',sit='坐下',skill='技能',sleep='打盹',stand='站立',stand2='站立变化',touch='触摸回应',tuozhuai='被提起',tuozhuai2='被提起 · 变化',victory='庆祝',walk='散步',wash='清洗',yun='晕乎乎',idle='日常待机',touch_special='特殊互动',touch_body='触摸回应',touch_head='摸头',wedding='誓约',home='返回港区',login='登录问候',complete='委托完成',mission='任务提醒',mail='收到邮件',mission_complete='任务完成',effect='场景效果',main_1='主界面 · 1',main_2='主界面 · 2',main_3='主界面 · 3')
for k,v in zip('event gold jump oil run stand touch walk'.split(),'事件 奖励 跳跃 补给 奔跑 站立 回应 走路'.split()):actions['dafuweng_'+k]='棋盘 · '+v
actions.update(diamond='钻石',gold='物资',oil='石油')
(prefix/'actions.tsv').write_text('\n'.join(k+'\t'+v for k,v in actions.items()),'utf-8')
stats=[]
for i,key in enumerate(['xuefeng','xuefeng_2','xuefeng_3','xuefeng_h','live_xuefeng','live_xuefeng_3']):
 folder=prefix/'models'/key;load(folder/'atlas.bin','Atlas')
 for f in sorted(folder.glob('*.yka')):
  n=load(f,'Motion')
  assert f.stem in actions,f
  for j in [0,n//2,n-1]:
   im=render(j,220)
   if im.getbbox() is None:print('empty',f,j)
  stats.append((key,f.stem,n))
 load(folder/('idle.yka' if i>=4 else 'normal.yka'),'Motion')
 im=render(5,480,2)
 im.save(folder/'cover.png')
 if i==0:
    # Taskbar icon comes from the rendered original model.
    im.crop((56,0,424,368)).save(prefix/'snow.ico',sizes=[(16,16),(24,24),(32,32),(48,48),(64,64),(128,128),(256,256)])
print(len(stats),sum(s[2] for s in stats),len(rows))
