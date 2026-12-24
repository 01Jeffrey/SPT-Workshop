"""Run with python tests/test_hideout.py. No game installation required."""
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'src/editor'))
from studio import Studio, History, DB, CFG, G, PRO, js, store

class Fixture(Studio):
    def rules(self):pass
    def player(self):pass
    def inventory(self):pass

def area(t,level=0,end=0):
    return dict(type=t,level=level,constructing=bool(end),completeTime=end,slots=[])

class HideoutTest(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.rt=Path(tmp.name)
        self.name='a'*24+'.json'
        self.file=self.rt/PRO/self.name
        self.db=self.rt/DB/'hideout/areas.json'
        for path in (self.file,self.db,self.rt/CFG/'trader.json'):
            path.parent.mkdir(parents=True)
        store(self.rt/G,dict(config=dict(exp=dict(level=dict(exp_table=[dict(exp=0)])))))
        store(self.rt/CFG/'trader.json',dict(updateTime=[]))
        self.defs=[dict(type=t,enabled=True,stages={str(n):dict(autoUpgrade=False) for n in range(3)})
                   for t in (3,4,10,11,22,25)]
        store(self.db,self.defs)
        self.areas=[area(10),area(3,1,4102444800),area(11,2),area(4,0,1),area(22),area(25),area(99)]
        self.save()
        self.hist=History(self.rt,self.rt,lambda:None)

    def save(self):
        pmc=dict(Info=dict(Nickname='测试',Level=1),Inventory=dict(items=[]),Skills={},Health={},
                 Hideout=dict(Areas=self.areas,Production={'keep':1}))
        data=dict(characters=dict(pmc=pmc,scav={}),untouched=True)
        self.original=json.dumps(data,indent=2,ensure_ascii=False).encode('utf-8-sig')
        self.file.write_bytes(self.original)

    def test_batch_and_undo(self):
        s=Fixture(self.rt)
        self.assertEqual([v['tag'] for v in s.fields.values()],['免材料建造下一级','跳过剩余工期'])
        plans,view=s.prepare(dict.fromkeys(s.fields,'开启'),[])
        self.assertEqual(list(plans),[PRO+self.name])
        self.assertEqual([v['old'] for v in view['changes']],['未开工','建造中'])
        self.assertEqual(self.file.read_bytes(),self.original)
        self.hist.commit(plans,s.titles)
        expected=js(self.original)
        for a in expected['characters']['pmc']['Hideout']['Areas'][:2]:
            a.update(constructing=True,completeTime=1)
        self.assertEqual(js(self.file.read_bytes()),expected)
        self.assertFalse(Fixture(self.rt).fields)
        self.hist.undo(self.name)
        self.assertEqual(self.file.read_bytes(),self.original)

    def test_conflict_and_invalid_input(self):
        s=Fixture(self.rt)
        key=next(iter(s.fields))
        for values in ({key:'3'},{key:'关闭'},{key.replace('completeTime','level'):'2'}):
            with self.assertRaises(ValueError):s.prepare(values,[])
        plans,_=s.prepare({key:'开启'},[])
        self.file.write_bytes(self.original+b' ')
        with self.assertRaises(ValueError):self.hist.commit(plans,s.titles)
        self.assertEqual(self.file.read_bytes(),self.original+b' ')

    def test_schema(self):
        before=Fixture(self.rt).fp
        self.defs[0]['enabled']=False
        self.defs[2]['stages']['1']['autoUpgrade']=True
        store(self.db,self.defs)
        s=Fixture(self.rt)
        self.assertNotEqual(s.fp,before)
        self.assertFalse(s.fields)
        self.db.unlink()
        self.assertFalse(Fixture(self.rt).fields)

    def test_malformed(self):
        self.areas=[area(10),area(10),area(3,True),area(4,end=-1),dict(type=11),None]
        self.save()
        self.assertFalse(Fixture(self.rt).fields)

if __name__=='__main__':unittest.main()
