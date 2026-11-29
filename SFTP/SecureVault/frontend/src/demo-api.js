// OFFLINE SIMULATION ONLY. No real authentication, server, SQL or SFTP.
// Data lives in JavaScript memory and resets on reload. Never use real documents here.
export function createDemoApi(){
  let signedIn=null, next=20;
  const now=()=>new Date().toISOString();const past=(days)=>new Date(Date.now()-days*86400000).toISOString();
  const users=[{id:'a',email:'admin@demo.local',displayName:'Quản trị hệ thống',role:'Admin',active:true,password:'Demo@123456',mustChangePassword:false},{id:'b',email:'member@demo.local',displayName:'Nguyễn Minh Anh',role:'Member',active:true,password:'Demo@123456',mustChangePassword:false},{id:'c',email:'auditor@demo.local',displayName:'Trần Hoàng',role:'Auditor',active:true,password:'Demo@123456',mustChangePassword:false},{id:'d',email:'linh@demo.local',displayName:'Phạm Thu Linh',role:'Member',active:true,password:'Demo@123456',mustChangePassword:false},{id:'e',email:'khoa@demo.local',displayName:'Lê Minh Khoa',role:'Member',active:false,password:'Demo@123456',mustChangePassword:false}];
  const fileRows=[['f1','Bao_cao_van_hanh_11-2026.csv','b',new Blob(['Co so,Trang thai,Ghi chu\n'+Array.from({length:200},(_,i)=>`Site ${i+1},Demo,Du lieu mo phong`).join('\n')])],['f2','Huong_dan_bao_mat.txt','a',new Blob(['SECUREVAULT - DEMO ONLY\nTai lieu mo phong.\n'.repeat(200)])],['f3','Danh_sach_tai_san.csv','d',new Blob(['Ma tai san,Mo ta,So luong\n'+Array.from({length:1300},(_,i)=>`TS-${i+1},Tai san demo,1`).join('\n')])],['f4','Checklist_QC_demo.txt','b',new Blob(['CHECKLIST DEMO\n1. Verify access\n2. Record transfer\n'.repeat(120)])]];
  const files=fileRows.map(([id,name,ownerId,blob],i)=>({id,name,ownerId,blob,sizeBytes:blob.size,updatedAt:past(i/4)}));
  const history=[{id:4,actorId:'b',actorName:users[1].displayName,action:'UPLOAD',target:files[0].name,success:true,createdAt:past(.04)},{id:3,actorId:'a',actorName:users[0].displayName,action:'DOWNLOAD',target:files[1].name,success:true,createdAt:past(.1)},{id:2,actorId:'d',actorName:users[3].displayName,action:'UPLOAD',target:files[2].name,success:true,createdAt:past(.3)},{id:1,actorId:'c',actorName:users[2].displayName,action:'LOGIN',target:users[2].email,success:false,createdAt:past(.6)}];
  function dto(u){const {password,...safe}=u;return {...safe};}
  function fail(message,status=400){const e=new Error(message);e.status=status;throw e;}
  function user(roles){if(!signedIn||!signedIn.active)fail('Bạn cần đăng nhập.',401);if(signedIn.mustChangePassword&&roles)fail('Bạn cần đổi mật khẩu.',403);if(roles&&!roles.includes(signedIn.role))fail('Không đủ quyền.',403);return signedIn;}
  function log(action,target,success=true,actor=signedIn){history.unshift({id:next++,actorId:actor?.id,actorName:actor?.displayName||'Anonymous',action,target,success,createdAt:now()});}
  function allowedFiles(){const u=user(['Admin','Member','Auditor']);return u.role==='Auditor'?[]:files.filter(f=>u.role==='Admin'||f.ownerId===u.id);}
  function allowedHistory(){const u=user(['Admin','Member','Auditor']);return history.filter(x=>u.role!=='Member'||x.actorId===u.id);}
  function cleanFile(f){const {blob,...meta}=f;return {...meta,ownerName:users.find(u=>u.id===f.ownerId)?.displayName||'—'};}
  function checkName(n){return typeof n==='string'&&n.length<=220&&n.trim()===n&&!/[\\/:*?"<>|\x00-\x1f]/.test(n)&&/\.(pdf|docx|xlsx|pptx|txt|csv|png|jpe?g)$/i.test(n);}
  function find(id){user(['Admin','Member']);const f=allowedFiles().find(x=>x.id===id);if(!f)fail('Không tìm thấy tệp.',404);return f;}
  function passwordOk(p){return typeof p==='string'&&p.length>=12&&p.length<=128&&/[a-z]/i.test(p)&&/\d/.test(p);}
  return {
    async me(){return signedIn?dto(user()):fail('Chưa đăng nhập.',401);},
    async login(email,password){const u=users.find(x=>x.email.toLowerCase()===email.toLowerCase());if(!u||!u.active||u.password!==password){log('LOGIN',email,false,u);fail('Email hoặc mật khẩu không hợp lệ.',401);}signedIn=u;log('LOGIN',email);return dto(u);},
    async logout(){user();log('LOGOUT','Session');signedIn=null;},
    async changePassword(currentPassword,newPassword){const u=user();if(u.password!==currentPassword||!passwordOk(newPassword)||newPassword===currentPassword)fail('Mật khẩu hiện tại hoặc mật khẩu mới không hợp lệ.');u.password=newPassword;u.mustChangePassword=false;log('CHANGE_PASSWORD','Account');return dto(u);},
    async dashboard(){const fs=allowedFiles(),hist=allowedHistory();return {fileCount:fs.length,totalBytes:fs.reduce((n,f)=>n+f.sizeBytes,0),transfers7d:hist.filter(x=>x.success&&['UPLOAD','DOWNLOAD'].includes(x.action)&&new Date(x.createdAt)>new Date(Date.now()-604800000)).length,activeUsers:signedIn.role==='Admin'?users.filter(x=>x.active).length:0};},
    async files(){user(['Admin','Member']);return allowedFiles().slice().sort((a,b)=>b.updatedAt.localeCompare(a.updatedAt)).map(cleanFile);},
    async history(){return allowedHistory().slice(0,200);},
    async users(){user(['Admin']);return users.map(dto);},
    async upload(f){const u=user(['Admin','Member']);if(!f.size||f.size>50*1024*1024||!checkName(f.name)){log('UPLOAD',f.name,false);fail('Tệp không hợp lệ: tối đa 50 MiB, PDF, Office mới, TXT, CSV, PNG, JPG.');}const row={id:'f'+next++,name:f.name,ownerId:u.id,blob:f,sizeBytes:f.size,updatedAt:now()};files.unshift(row);log('UPLOAD',f.name);return cleanFile(row);},
    async download(f){const row=find(f.id);const url=URL.createObjectURL(row.blob);const a=document.createElement('a');a.href=url;a.download=row.name;document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);log('DOWNLOAD',row.name);},
    async rename(id,name){const f=find(id);if(!checkName(name)||name.split('.').pop().toLowerCase()!==f.name.split('.').pop().toLowerCase())fail('Tên không hợp lệ hoặc thay đổi phần mở rộng.');log('RENAME',f.name+' → '+name);f.name=name;f.updatedAt=now();return cleanFile(f);},
    async remove(id){const f=find(id);files.splice(files.indexOf(f),1);log('DELETE',f.name);},
    async createUser(data){user(['Admin']);if(!data.displayName.trim()||!/^\S+@\S+\.\S+$/.test(data.email)||!['Admin','Member','Auditor'].includes(data.role)||!passwordOk(data.password))fail('Thông tin hoặc mật khẩu không hợp lệ.');if(users.some(u=>u.email.toLowerCase()===data.email.toLowerCase()))fail('Email đã tồn tại.',409);const u={id:'u'+next++,...data,active:true,mustChangePassword:true};users.push(u);log('CREATE_USER',u.email);return dto(u);},
    async updateUser(id,data){const a=user(['Admin']);if(id===a.id||!['Admin','Member','Auditor'].includes(data.role))fail('Không thể sửa quyền của chính mình.');const u=users.find(x=>x.id===id);if(!u)fail('Không tìm thấy tài khoản.',404);Object.assign(u,data);log('UPDATE_USER',u.email);return dto(u);}
  };
}
