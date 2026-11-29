"""Run with python + playwright + Chromium (offline preview)."""
from pathlib import Path
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path='/usr/bin/chromium',headless=True,args=['--no-sandbox'])
    page=browser.new_page(viewport={'width':1440,'height':1050},accept_downloads=True)
    errors=[];page.on('pageerror',lambda error: errors.append(str(error)))
    page.set_content((root/'preview.html').read_text())
    page.get_by_role('heading',name='Đăng nhập',exact=True).wait_for()
    page.get_by_role('button',name='admin@demo.local',exact=True).click()
    page.get_by_role('button',name='Đăng nhập',exact=True).click()
    page.get_by_text('4',exact=True).first.wait_for()
    page.screenshot(path='/mnt/data/SecureVault_Dashboard.png',full_page=True)
    page.locator('input[type=file]').set_input_files({'name':'kiemthu.txt','mimeType':'text/plain','buffer':b'Demo test bytes'})
    page.get_by_role('heading',name='Quản lý tệp tin').wait_for()
    page.get_by_text('kiemthu.txt',exact=True).wait_for()
    page.get_by_role('button',name='Đổi tên kiemthu.txt',exact=True).click()
    page.get_by_label('Tên tệp mới').fill('da-doi-ten.txt')
    page.get_by_role('button',name='Xác nhận',exact=True).click()
    page.get_by_text('da-doi-ten.txt',exact=True).wait_for()
    with page.expect_download() as info:
        page.get_by_role('button',name='Tải xuống da-doi-ten.txt',exact=True).click()
    assert info.value.suggested_filename=='da-doi-ten.txt'
    assert Path(info.value.path()).read_bytes()==b'Demo test bytes'
    page.get_by_role('button',name='Xóa da-doi-ten.txt',exact=True).click()
    page.get_by_role('button',name='Xóa tệp',exact=True).click()
    page.get_by_text('da-doi-ten.txt',exact=True).wait_for(state='detached')
    page.get_by_role('button',name='Lịch sử giao dịch',exact=True).click()
    assert page.get_by_text('Xóa tệp',exact=True).count()>0
    page.get_by_role('button',name='Người dùng',exact=True).click()
    page.get_by_role('button',name='Thêm người dùng',exact=True).click()
    page.get_by_label('Họ và tên').fill('Tester Demo')
    page.get_by_label('Email',exact=True).fill('tester@demo.local')
    page.get_by_label('Mật khẩu tạm (ít nhất 12 ký tự)').fill('NewDemo@123456')
    page.get_by_role('button',name='Xác nhận',exact=True).click()
    page.get_by_text('tester@demo.local',exact=True).wait_for()
    page.get_by_role('button',name='Đăng xuất',exact=True).click()
    page.get_by_role('button',name='member@demo.local',exact=True).click()
    page.get_by_role('button',name='Đăng nhập',exact=True).click()
    page.get_by_role('button',name='Quản lý tệp',exact=True).click()
    assert page.get_by_text('Bao_cao_van_hanh_11-2026.csv',exact=True).count()==1
    assert page.get_by_text('Huong_dan_bao_mat.txt',exact=True).count()==0
    assert page.get_by_role('button',name='Người dùng',exact=True).count()==0
    page.get_by_role('button',name='Đăng xuất',exact=True).click()
    page.get_by_role('button',name='auditor@demo.local',exact=True).click()
    page.get_by_role('button',name='Đăng nhập',exact=True).click()
    page.get_by_role('heading',name='Xin chào, Trần Hoàng!').wait_for()
    assert page.get_by_role('button',name='Quản lý tệp',exact=True).count()==0
    assert page.get_by_role('button',name='Người dùng',exact=True).count()==0
    assert page.get_by_role('button',name='Lịch sử giao dịch',exact=True).count()==1
    assert not errors,errors
    page.set_viewport_size({'width':390,'height':844})
    page.get_by_role('button',name='Menu',exact=True).click()
    page.get_by_role('button',name='Đăng xuất',exact=True).click()
    page.get_by_role('heading',name='Đăng nhập',exact=True).wait_for()
    assert page.evaluate('document.documentElement.scrollWidth <= window.innerWidth')
    print('PASS: offline login, upload, rename, byte-identical download, delete, audit, create user, member isolation, auditor restrictions, mobile login.')
    browser.close()
