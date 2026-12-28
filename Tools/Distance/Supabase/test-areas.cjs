// Run this in-memory fixture with PGlite installed. No network or accounts.
const {PGlite}=require('@electric-sql/pglite'),fs=require('fs'),assert=require('node:assert/strict');
(async()=>{
 const db=new PGlite();
 const A='11111111-1111-4111-8111-111111111111',B='22222222-2222-4222-8222-222222222222',C='33333333-3333-4333-8333-333333333333';
 await db.exec(`create role anon;create role authenticated;create schema auth;
 create table auth.users(id uuid primary key);insert into auth.users values ('${A}'),('${B}'),('${C}');
 create function auth.uid() returns uuid language sql as $$select current_setting('fixture.uid')::uuid$$;`);
 for(const f of ['002_links','003_people','004_areas','004_areas'])await db.exec(fs.readFileSync(__dirname+'/'+f+'.sql','utf8'));
 const run=async (id,expr)=>{await db.exec("set role authenticated; set fixture.uid='"+id+"'");return (await db.query("select public."+expr+" as data")).rows[0].data};
 const list=id=>run(id,"distance_areas('list')").then(x=>x.items);
 for(const id of [B,C]){let inv=await run(A,"distance_link('issue')");await run(id,"distance_link('accept','"+inv.code+"')")}
 const link=(await list(B))[0].id;
 const rpc=(id,op,body='null')=>run(id,"distance_areas('"+op+"','"+link+"',"+body+")");
 const cell='null,1234,27000,50,5';
 await rpc(A,'share','1796236');assert.equal((await list(B))[0].theirs,1796236);
 await assert.rejects(rpc(C,'area',cell));await assert.rejects(rpc(A,'area','null,99999,0,50,5'));
 await assert.rejects(rpc(A,'area','null,200,27000,50,130'));
 await rpc(A,'area',cell);const a=(await list(A)).find(x=>x.id===link);
 assert(a.lease&&a.mineLeft>86390);assert.equal(a.mine,0);
 const b=(await list(B))[0];assert.equal(b.gx,1234);assert(!b.lease&&b.areaLeft>0&&b.theirs===0);
 assert(!(await list(C))[0].areaLeft);
 assert.equal((await run(B,"distance_people('list')")).items[0].theirs,0);
 await assert.rejects(rpc(B,'refresh',cell+",'"+a.lease+"'"));
 await rpc(A,'refresh',"null,2345,27000,100,1,'"+a.lease+"'");
 assert.equal((await list(B))[0].gx,2345);
 await rpc(B,'area',cell);
 await run(A,"distance_people('share','"+link+"',null)");
 assert(!(await list(B))[0].areaLeft);assert((await list(A)).find(x=>x.id===link).areaLeft>0);
 await assert.rejects(rpc(A,'refresh',cell+",'"+a.lease+"'"));
 await rpc(A,'area',cell);await assert.rejects(rpc(A,'refresh',cell+",'"+a.lease+"'"));
 await rpc(A,'share','1796236');assert(!(await list(B))[0].areaLeft);
 await assert.rejects(db.query('select * from distance_private.areas'));
 await db.exec("reset role; update distance_private.areas set until_at=now()-interval '1 second'");
 assert(!(await list(A)).find(x=>x.id===link).areaLeft);
 await rpc(A,'area',cell);await rpc(B,'unlink');assert.equal((await list(B)).length,0);
 await db.exec('reset role');assert.equal((await db.query('select * from distance_private.areas')).rows.length,0);
 await db.exec('set role anon');await assert.rejects(db.query("select public.distance_areas('list')"));
 await db.close();console.log('PASS 004: rerun, 3 users, city, grid, wrong peer, refresh, old/new revoke, expiry, unlink, role grants')
})().catch(err=>{console.error(err.message,err.where);process.exit(1)})
