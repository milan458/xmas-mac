// Entry point for the skydriftmac.app Worker (wrangler.jsonc "main"). The code is in lib.js; this file
// must export nothing but the default handler, or the Worker fails to start.
import { handler } from './lib.js';
export default handler;
