export function createApi() {
  let csrf = '';
  async function request(path, method = 'GET', body) {
    if (method !== 'GET' && !csrf) await token();
    const headers = {};
    if (method !== 'GET') headers['X-CSRF-TOKEN'] = csrf;
    if (body && !(body instanceof FormData)) headers['Content-Type'] = 'application/json';
    const r = await fetch('/api' + path, {method, headers, credentials:'same-origin', body: body instanceof FormData ? body : body ? JSON.stringify(body) : undefined});
    if (!r.ok) { let msg; try { const data = await r.json(); msg = data.error || data.title; } catch {} const e = new Error(msg || `Yêu cầu thất bại (${r.status})`); e.status = r.status; throw e; }
    return r.status === 204 ? null : r.json();
  }
  async function token() { csrf = (await request('/auth/csrf')).token; }
  return {
    me: () => request('/auth/me'),
    async login(email,password) { const u=await request('/auth/login','POST',{email,password}); csrf=''; await token(); return u; },
    async logout() { await request('/auth/logout','POST'); csrf=''; },
    async changePassword(currentPassword,newPassword) { const u=await request('/auth/password','POST',{currentPassword,newPassword}); csrf=''; await token(); return u; },
    dashboard: () => request('/dashboard'), files: () => request('/files'), history: () => request('/history'), users: () => request('/users'),
    async upload(file) { const f = new FormData(); f.append('file',file); return request('/files','POST',f); },
    async download(file) { const r = await fetch('/api/files/'+file.id+'/download',{credentials:'same-origin'}); if(!r.ok) {const e = new Error('Không thể tải tệp ('+r.status+')');e.status=r.status;throw e;} saveBlob(await r.blob(),file.name); },
    rename: (id,name) => request('/files/'+id,'PATCH',{name}), remove: id => request('/files/'+id,'DELETE'),
    createUser: data => request('/users','POST',data), updateUser: (id,data) => request('/users/'+id,'PATCH',data)
  };
}
function saveBlob(blob,name) { const url=URL.createObjectURL(blob);const a=document.createElement('a');a.href=url;a.download=name;document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000); }
