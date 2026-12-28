// Run this in-memory fixture with PGlite installed. No network or accounts.
const {PGlite}=require('@electric-sql/pglite'),fs=require('fs'),assert=require('node:assert/strict');
(async()=>{
 const db=new PGlite();
 const A='11111111-1111-4111-8111-111111111111',B='22222222-2222-4222-8222-222222222222',C='33333333-3333-4333-8333-333333333333';
 await db.exec(`create role anon;create role authenticated;create schema auth;
 create table auth.users(id uuid primary key);insert into auth.users values ('${A}'),('${B}'),('${C}');
 create function auth.uid() returns uuid language sql as $$select current_setting('fixture.uid')::uuid$$;`);
 for(const f of ['002_links','003_people','004_areas','005_mutual','005_mutual'])await db.exec(fs.readFileSync(__dirname+'/'+f+'.sql','utf8'));
 const run=async (id,expr)=>{await db.exec("set role authenticated; set fixture.uid='"+id+"'");return (await db.query("select public."+expr+" as data")).rows[0].data};
 const list=id=>run(id,"distance_areas('list')").then(x=>x.items);
 for(const id of [B,C]){let inv=await run(A,"distance_link('issue')");await run(id,"distance_link('accept','"+inv.code+"')")}
 const link=(await list(B))[0].id;
 const rpc=(id,op,body='null')=>run(id,"distance_areas('"+op+"','"+link+"',"+body+")");

 const call=(id,v=id,on=true,tap=null)=>run(id,"distance_mutual('"+link+"','"+v+"',"+on+","+(tap?"'"+tap+"'":"null")+")");
 assert(!(await call(A)).together);
 await assert.rejects(call(C));
 assert((await call(B)).together);
 assert((await call(A,A,true,C)).together);
 assert.equal((await call(B)).echo,C);
 await call(A,C);await call(A,A,false);
 assert((await call(B)).together);assert.equal((await call(B)).echo,'');
 await call(A,C,false);assert(!(await call(B)).together);
 await call(A);await assert.rejects(db.query('select * from distance_private.listening'));
 await db.exec("reset role; update distance_private.listening set touched=now()-interval '5 seconds'");
 assert(!(await call(B)).together);
 await rpc(B,'unlink');await assert.rejects(call(A));
 await db.exec('reset role');assert.equal((await db.query('select * from distance_private.listening')).rows.length,0);
 await db.exec('set role anon');await assert.rejects(db.query("select public.distance_mutual('"+link+"','"+A+"')"));
 await db.close();console.log('PASS 005: mutual agreement, wrong peer, echo, stale leave, timeout, unlink, role grants')
})().catch(err=>{console.error(err.message,err.where);process.exit(1)})
