// Throwaway protocol experiment; no application dependency or real tenant data.
import {randomBytes,createPublicKey,verify,createHash} from 'node:crypto';
import {mkdtemp,writeFile,rm,mkdir,readFile} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import {join,resolve,dirname,basename} from 'node:path';
import {execFileSync} from 'node:child_process';
const image='quay.io/keycloak/keycloak@sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007';
const issuer='http://127.0.0.1:4311/realms/enter-p0',audience='enter-p0-api';
const name='enter-p0-identity',secret=randomBytes(32).toString('hex'),checks=[];
const scriptSha256=createHash('sha256').update(await readFile(new URL('./run.mjs',import.meta.url))).digest('hex');
const docker=(...args)=>execFileSync('docker',args,{encoding:'utf8',stdio:['ignore','pipe','pipe']}).trim();
const dir=await mkdtemp(join(tmpdir(),'enter-p0-oidc-'));let created=false;
const client=id=>({clientId:id,secret,enabled:true,publicClient:false,serviceAccountsEnabled:true,standardFlowEnabled:false,directAccessGrantsEnabled:false,protocol:'openid-connect',protocolMappers:[
 {name:'audience',protocol:'openid-connect',protocolMapper:'oidc-audience-mapper',config:{'included.custom.audience':id==='probe'?audience:'other-api','access.token.claim':'true'}},
 {name:'untrusted-tenant',protocol:'openid-connect',protocolMapper:'oidc-hardcoded-claim-mapper',config:{'claim.name':'tenant_id','claim.value':'intruder-tenant','jsonType.label':'String','access.token.claim':'true'}}]});
function assert(name,condition){checks.push({name,result:condition?'pass':'fail'});if(!condition)throw new Error('Check failed: '+name);}
function expectDeny(name,fn){let denied=false;try{fn();}catch{denied=true;}assert(name,denied);}
try{
  await writeFile(join(dir,'realm.json'),JSON.stringify({realm:'enter-p0',enabled:true,sslRequired:'none',accessTokenLifespan:120,clients:[client('probe'),client('other')]}));
  // Fail if another run owns the named container. Never remove an existing container.
  const containers=docker('ps','-a','--format','{{.Names}}').split(/\r?\n/);
  if(containers.includes(name))throw new Error('Container name already exists; do not disturb another run.');
  docker('run','-d','--name',name,'--memory','768m','--cpus','1','-p','127.0.0.1:4311:8080','--mount',`type=bind,source=${dir},target=/opt/keycloak/data/import,readonly`,image,'start-dev','--import-realm');created=true;
  const deadline=Date.now()+180000;let discovery;
  while(Date.now()<deadline){try{const r=await fetch(issuer+'/.well-known/openid-configuration');if(r.ok){discovery=await r.json();break;}}catch{}await new Promise(r=>setTimeout(r,1000));}
  if(!discovery)throw new Error('Keycloak did not become ready within180s');
  assert('discovery issuer exact match',discovery.issuer===issuer);
  const keys=(await (await fetch(discovery.jwks_uri)).json()).keys;
  const token=async id=>{const response=await fetch(discovery.token_endpoint,{method:'POST',headers:{'content-type':'application/x-www-form-urlencoded'},body:new URLSearchParams({grant_type:'client_credentials',client_id:id,client_secret:secret})});if(!response.ok)throw new Error('Token endpoint status '+response.status);return (await response.json()).access_token;};
  const raw=await token('probe'),wrongAudience=await token('other');
  function validate(raw,{expectedIssuer=issuer,now=Math.floor(Date.now()/1000),trustedKeys=keys}={}){
    const parts=raw.split('.');if(parts.length!==3)throw new Error('malformed');
    const [h,p,s]=parts,header=JSON.parse(Buffer.from(h,'base64url')),claims=JSON.parse(Buffer.from(p,'base64url'));
    if(header.alg!=='RS256'||header.typ!=='JWT')throw new Error('unsupported header');
    const jwk=trustedKeys.find(k=>k.kid===header.kid&&k.use==='sig'&&k.kty==='RSA');if(!jwk)throw new Error('unknown signing key');
    if(!verify('RSA-SHA256',Buffer.from(h+'.'+p),createPublicKey({key:jwk,format:'jwk'}),Buffer.from(s,'base64url')))throw new Error('signature');
    if(claims.iss!==expectedIssuer||!(Array.isArray(claims.aud)?claims.aud:[claims.aud]).includes(audience))throw new Error('issuer/audience');
    if(!Number.isSafeInteger(claims.exp)||claims.exp<=now||!Number.isSafeInteger(claims.iat)||claims.iat>now||(claims.nbf!==undefined&&(!Number.isSafeInteger(claims.nbf)||claims.nbf>now))||typeof claims.sub!=='string'||!claims.sub)throw new Error('lifetime/subject');
    return claims;
  }
  const claims=validate(raw);
  assert('real Keycloak signed access token accepted',claims.tenant_id==='intruder-tenant');
  expectDeny('empty trusted JWKS cache fails closed',()=>validate(raw,{trustedKeys:[]}));
  expectDeny('wrong issuer configuration denied',()=>validate(raw,{expectedIssuer:issuer+'/different'}));
  expectDeny('real token for other audience denied',()=>validate(wrongAudience));
  const parts=raw.split('.'),payload=JSON.parse(Buffer.from(parts[1],'base64url'));payload.sub='forged';parts[1]=Buffer.from(JSON.stringify(payload)).toString('base64url');
  expectDeny('tampered payload signature denied',()=>validate(parts.join('.')));
  expectDeny('expired boundary denied (injected clock)',()=>validate(raw,{now:claims.exp}));
  expectDeny('future issued-at denied (injected clock)',()=>validate(raw,{now:claims.iat-1}));
  // ERP-owned authority: keyed by verified issuer+subject, mutable latest revision.
  const principal=claims.iss+'|'+claims.sub;
  const membership=new Map([[principal,{active:true,tenant:'tenant-a',companies:new Set(['company-a']),permissions:new Set(['ap.invoice.view','mdm.party.bank.view']),version:1}]]);
  const revokedTokens=new Set();
  const resource={tenant:'tenant-a',company:'company-a',id:'INV-1',total:'1600000',bankAccount:'SYNTHETIC-BANK-001'};
  const replays=new Map();let mutations=0;
  function authorize(raw,tenant,company,permission){const c=validate(raw);if(revokedTokens.has(c.jti))throw new Error('revoked session token');const m=membership.get(c.iss+'|'+c.sub);if(!m?.active||m.tenant!==tenant||!m.companies.has(company)||!m.permissions.has(permission))throw new Error('current ERP grant denied');return m;}
  function execute(raw,tenant,company,idempotencyKey){
    const m=authorize(raw,tenant,company,'ap.invoice.view');
    if(resource.tenant!==tenant||resource.company!==company)throw new Error('404');
    const key=principal+'|'+tenant+'|'+company+'|'+idempotencyKey;
    if(!replays.has(key)){replays.set(key,{resourceId:resource.id});mutations++;}
    // Cache only reference. Re-read/project under current grant; never replay old PII bytes.
    return {id:resource.id,total:resource.total,...(m.permissions.has('mdm.party.bank.view')?{bankAccount:resource.bankAccount}:{})};
  }
  assert('selected ERP membership accepted despite untrusted token tenant',execute(raw,'tenant-a','company-a','key1').id==='INV-1');
  expectDeny('JWT tenant claim cannot select intruder tenant',()=>execute(raw,'intruder-tenant','company-a','key1'));
  expectDeny('cross-company request denied',()=>execute(raw,'tenant-a','company-b','key1'));
  const m=membership.get(principal);m.permissions.delete('mdm.party.bank.view');m.version++;
  assert('replay after field revoke reprojects without PII',!('bankAccount' in execute(raw,'tenant-a','company-a','key1')));
  assert('idempotent reference replay no duplicate side effect',mutations===1);
  m.permissions.delete('ap.invoice.view');m.version++;
  expectDeny('replay after role revoke denied',()=>execute(raw,'tenant-a','company-a','key1'));
  m.permissions.add('ap.invoice.view');m.active=false;m.version++;
  expectDeny('ended membership denied with otherwise valid token',()=>execute(raw,'tenant-a','company-a','key2'));
  m.active=true;revokedTokens.add(claims.jti);
  expectDeny('ERP session revocation denied with signed token',()=>execute(raw,'tenant-a','company-a','key2'));
  const evidence={recordedAt:new Date().toISOString(),kind:'throwaway_architecture_spike',runtime:process.version,image,imageId:docker('inspect',name,'--format','{{.Image}}'),memoryLimitBytes:Number(docker('inspect',name,'--format','{{.HostConfig.Memory}}')),issuer,audience,grant:'client_credentials',scope:'synthetic tenant-a/company-a',checks,limitations:['OAuth service identity only; browser auth-code+PKCE, user login, MFA and IdP logout not exercised','Expiry and future iat use injected verifier clock, not elapsed real-token expiration','Membership/replay/session revocation stores are in memory, single-process; no distributed invalidation evidence','Pinned historical Keycloak26.4.7 is isolated experiment only, not product support/security approval','Local HTTP loopback dev mode only; no TLS, production topology or G1/G0 conclusion'],releaseGate:'pending'};
  evidence.scriptSha256=scriptSha256;
  await mkdir(new URL('./evidence/',import.meta.url),{recursive:true});await writeFile(new URL('./evidence/result.json',import.meta.url),JSON.stringify(evidence,null,2)+'\n');
  console.log(JSON.stringify({checks:checks.length,passed:checks.filter(c=>c.result==='pass').length,evidence:'spikes/p0-identity/evidence/result.json',gate:'pending'}));
}catch(error){console.error(error.message);process.exitCode=1;}
finally{
  if(created){docker('stop','-t','5',name);docker('rm',name);}
  const cleanupTarget=resolve(dir),allowedParent=resolve(tmpdir());
  if(dirname(cleanupTarget).toLowerCase()!==allowedParent.toLowerCase()||!basename(cleanupTarget).startsWith('enter-p0-oidc-'))throw new Error('Unsafe temp cleanup path');
  await rm(cleanupTarget,{recursive:true,force:true});
}
