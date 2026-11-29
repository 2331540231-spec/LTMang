"""Build the offline preview from local UMD React/ReactDOM assets (MIT)."""
import sys
from pathlib import Path
root=Path(__file__).resolve().parents[1]
react,dom=(Path(x).read_text() for x in sys.argv[1:3])
css=(root/'frontend/src/styles.css').read_text()
app=(root/'frontend/src/app.js').read_text().replace('export function createApp','function createApp',1)
api=(root/'frontend/src/demo-api.js').read_text().replace('export function createDemoApi','function createDemoApi',1)
license_text='''React and ReactDOM: Copyright (c) Facebook, Inc. and its affiliates. MIT License. Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions: The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software. THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.'''
html='<!doctype html><html lang="vi"><head><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>SecureVault | Offline demo</title><style>'+css+'</style></head><body><div id="root"></div><!-- '+license_text+' --><script>'+react+'\n</script><script>'+dom+'\n</script><script>'+app+'\n'+api+'\nReactDOM.render(React.createElement(createApp(React),{api:createDemoApi(),demo:true}),document.getElementById("root"));</script></body></html>'
(root/'preview.html').write_text(html)
