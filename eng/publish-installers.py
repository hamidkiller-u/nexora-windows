"""Publish exactly two Windows installers. Updater internals never become release assets."""
from pathlib import Path
import argparse,hashlib,json,os,re,urllib.request,urllib.parse

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--version',required=True)
    parser.add_argument('--directory',type=Path,required=True)
    parser.add_argument('--repository',default='hamidkiller-u/nexora-windows')
    parser.add_argument('--commit',required=True)
    parser.add_argument('--publish',action='store_true')
    args=parser.parse_args()
    if not re.fullmatch(r'\d+\.\d+\.\d+',args.version):raise ValueError('Invalid release version')
    paths=[args.directory/f'Nexora-Setup-{args.version}-{arch}.exe' for arch in ['x64','x86']]
    expected={p.name for p in paths}
    hashes={}
    for p in paths:
        with p.open('rb') as stream:
            if stream.read(2)!=b'MZ' or not 1_000_000<p.stat().st_size<262_144_000:raise ValueError('Invalid installer: '+p.name)
            stream.seek(0);hashes[p.name]='sha256:'+hashlib.file_digest(stream,'sha256').hexdigest()
    print(json.dumps({'version':args.version,'assets':sorted(expected),'publish':args.publish}),flush=True)
    if not args.publish:return
    token=os.environ.get('GITHUB_TOKEN') or os.environ['NEXORA_GITHUB_TOKEN']
    def request(path,method='GET',body=None,kind='application/json'):
        url=path if path.startswith('https://') else 'https://api.github.com/repos/'+args.repository+path
        data=json.dumps(body).encode() if isinstance(body,dict) else body
        headers={'User-Agent':'Nexora-installer-publication','Authorization':'Bearer '+token,'Accept':'application/vnd.github+json','Content-Type':kind,'Cache-Control':'no-cache'}
        with urllib.request.urlopen(urllib.request.Request(url,data=data,headers=headers,method=method),timeout=600) as response:
            content=response.read()
            return json.loads(content) if content else None
    releases=request('/releases?per_page=100')
    release=next((r for r in releases if r['tag_name']=='v'+args.version),None)
    if release is None:
        release=request('/releases','POST',{'tag_name':'v'+args.version,'target_commitish':args.commit,'name':'Nexora Windows '+args.version,'draft':True,'prerelease':False,'body':'نکسورا ویندوز '+args.version+'\n\nنسخهٔ مناسب ویندوز خود را دانلود و اجرا کنید:\n- x64: ویندوز ۶۴ بیتی\n- x86: ویندوز ۳۲ بیتی\n\nفایل‌های آپدیتر از فهرست دانلود عمومی جدا شده‌اند. ارتقا از داخل برنامه همچنان در دسترس است.'})
    if not release['draft']:raise ValueError('Already published; inspect instead of overwriting')
    existing={a['name']:a for a in request('/releases/'+str(release['id'])+'/assets')}
    if not set(existing)<=expected:raise ValueError('Unexpected public asset; refusing mixed publication')
    for p in paths:
        if p.name in existing and existing[p.name].get('state')=='starter' and existing[p.name].get('digest') is None:
            request('/releases/assets/'+str(existing[p.name]['id']),'DELETE')
            del existing[p.name]
        if p.name in existing:
            if existing[p.name].get('digest')!=hashes[p.name]:raise ValueError('Existing draft installer differs')
            continue
        url=release['upload_url'].split('{')[0]+'?name='+urllib.parse.quote(p.name)
        asset=request(url,'POST',p.read_bytes(),'application/octet-stream')
        if asset.get('digest')!=hashes[p.name] or asset['size']!=p.stat().st_size:raise ValueError('Upload verification failed')
        print('UPLOADED '+p.name,flush=True)
    assets=request('/releases/'+str(release['id'])+'/assets')
    if {a['name'] for a in assets}!=expected:raise ValueError('Release must contain exactly the two installers')
    result=request('/releases/'+str(release['id']),'PATCH',{'draft':False,'make_latest':'true'})
    print(json.dumps({'published':result['html_url'],'assets':sorted(expected)}),flush=True)

if __name__=='__main__':main()
