// Takes the pictures of the help in the panel (docs/03-design/CMS-UX.md, "Help"). See README.md for how to run it.
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(`${process.env.NODE_PATH ?? process.cwd()}/`)('playwright');
const root = join(dirname(fileURLToPath(import.meta.url)), '../..');
const cms = join(root, 'src/Orak.Web.Cms');
const url = process.env.CMS_URL ?? 'http://cms.orak.localhost:5001';

// Of a shop that sells no fabric: only the pictures that would show some, beside those with fabric. The same for clothes.
const ending = { general: '-general', clothing: '-clothing' }[process.env.CMS_SHOP] ?? '';
const isClothing = ending === '-clothing';

// The words on the buttons come from the same file as in the panel.
const resources = readFileSync(join(root, 'src/Common.Web/SharedResource.resx'), 'utf8');
const unescape = text => text.replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&amp;', '&');
const t = key => {
  const found = resources.match(new RegExp(`name="${key.replaceAll('.', '\\.')}"[^>]*><value>([^<]*)<`));
  if (!found) throw new Error(`No resource ${key}`);
  return unescape(found[1]);
};
const typed = file => JSON.parse(readFileSync(join(dirname(fileURLToPath(import.meta.url)), file), 'utf8'));
const demo = ending ? { ...typed('demo.json'), ...typed(`demo${ending}.json`) } : typed('demo.json');
const only = process.argv.length > 2 ? process.argv.slice(2) : demo.pictures ?? [];

const width = 360;
const style = `
  #mud-snackbar-container, .mud-snackbar-location-bottom-center, .waiting, .content > .mud-alert, .content > * > .mud-alert-text-warning { display: none !important; }
  #help-ring { position: fixed; z-index: 9999; border: 3px solid #d93025; border-radius: 10px; }
  *, *::before, *::after { animation: none !important; transition: none !important; caret-color: transparent !important; }`;

const browser = await chromium.launch();
const state = await signIn();
const sizes = {};
mkdirSync(join(cms, 'wwwroot/help'), { recursive: true });
const converter = await (await browser.newContext()).newPage();

// Those of one list change the same order, so they follow each other; the lists do not touch each other.
const lists = [
  async page => {
    await openOrder(page, 0);
    await shot(page, 'order-prepare', button(page, 'Cms.Order.Prepare'));
    await button(page, 'Cms.Order.Prepare').click();
    await button(page, 'Cms.Order.Ship').waitFor();
    await shot(page, 'order-address', button(page, 'Cms.Order.CopyAddress'));
    await button(page, 'Cms.Order.Ship').click();
    const dialog = page.locator('.mud-dialog');
    await dialog.getByLabel(t('Cms.Order.TrackingCode')).fill(demo.trackingCode);
    await shot(page, 'order-ship', dialog.locator('.mud-input-control').first(), { height: 420 });
    await dialog.getByRole('button', { name: t('Cms.Order.Ship') }).click();
    await button(page, 'Cms.Order.Deliver').waitFor();
    await shot(page, 'return-button', link(page, 'Cms.Return.Title'), { height: 200 });
    await link(page, 'Cms.Return.Title').click();
    if (isClothing) {
      await page.locator('.mud-input-control.mud-select').first().click();
      await page.locator('.mud-popover-open .mud-list-item', { hasText: t('Cms.Return.Reason.WrongSize') }).click();
      await page.locator('.mud-popover-open').waitFor({ state: 'detached' });
      await shot(page, 'change-size-reason', page.locator('.mud-input-control.mud-select').first(), { height: 260, own: true });
    }
    const quantity = page.getByLabel(t('Cms.Return.Quantity')).first();
    await quantity.fill('1');
    await quantity.blur();
    await shot(page, 'return-lines', page.locator('.form-line').first(), { height: 380 });
  },
  async page => {
    await openOrder(page, 1);
    await shot(page, 'order-cancel', button(page, 'Cms.Order.Cancel'), { height: 200 });
    await button(page, 'Cms.Order.Cancel').click();
    const dialog = page.locator('.mud-dialog');
    await dialog.locator('.mud-input-control.mud-select').click();
    await page.locator('.mud-popover-open .mud-list-item').first().click();
    await shot(page, 'order-cancel-reason', dialog.locator('.mud-input-control.mud-select'), { height: 320 });
    await dialog.getByRole('button', { name: t('Cms.Order.Cancel') }).click();
    await button(page, 'Cms.Order.RefundSave').waitFor();
    await shot(page, 'order-refund', button(page, 'Cms.Order.RefundSave'), { height: 300 });
  },
  async page => {
    await open(page, '/shop/orders?queue=0');
    await page.locator('input[type=search]').first().fill(demo.buyerMobile);
    await page.waitForTimeout(1200);
    await shot(page, 'order-search', page.locator('.mud-input-control').first(), { height: 380 });
    await open(page, '/shop/orders/new');
    await shot(page, 'manual-kind', page.locator('.mud-radio-group'), { height: 220 });
    await page.getByLabel(t(isClothing ? 'Cms.ManualOrder.Search.Clothing' : 'Cms.ManualOrder.Search')).fill(demo.productSearch);
    await page.locator('.item-list--choices').waitFor();
    await shot(page, 'manual-lines', page.locator('.item-list--choices .mud-button-root').first(), { height: 340 });
    await open(page, '/');
    await shot(page, 'home-sales', page.locator('.tiles--money'), { height: 260 });
    await open(page, '/shop/reports/sales');
    await shot(page, 'sales-report', page.locator('.report-range'), { height: 420 });
  },
  async page => {
    await open(page, `/shop/products?q=${encodeURIComponent(demo.productSearch)}`);
    await shot(page, 'product-add', link(page, 'Cms.Products.Add'));
    await shot(page, 'prices-button', link(page, 'Cms.Prices.Title'));
    await shot(page, 'product-status', page.locator('.item-list__item .status').first());
    await shot(page, 'quick-edit-button', page.locator('.item-list__tools .mud-button-root').first());
    await page.locator('.item-list__tools .mud-button-root').first().click();
    await shot(page, 'quick-edit', page.locator('.mud-dialog .mud-input-control').first(), { height: 480 });
    await open(page, '/shop/products/prices');
    await page.getByLabel(t('Cms.Prices.Value')).fill(demo.percent);
    await shot(page, 'prices-form', button(page, 'Cms.Prices.Preview'), { height: 460, at: 0.8 });
  },
  async page => {
    await open(page, `/shop/products?q=${encodeURIComponent(demo.productSearch)}`);
    await page.locator('.item-list__name a').first().click();
    await page.locator('#section-images').waitFor();
    await shot(page, 'photo-choose', page.locator('#section-images').getByRole('button', { name: t('Cms.Images.Choose'), exact: true }), { height: 300 });
    await shot(page, 'photo-cover', page.locator('.image-gallery__item .mud-button-root', { hasText: t('Cms.Images.MakeCover') }).first(), { height: 380 });
    await page.locator('.save-bar').getByLabel(t('Cms.Form.More')).click();
    await page.locator('.mud-popover-open .mud-menu-item').first().waitFor();
    await shot(page, 'hide-menu', page.locator('.mud-popover-open').getByText(t('Cms.Publish.ToDraft')), { height: 300 });
  },
  async page => {
    await open(page, '/shop/products/new');
    await page.getByLabel(t('Cms.Product.Name'), { exact: false }).first().fill(demo.product.name);
    await page.locator('#section-main .mud-input-control.mud-select').click();
    await page.locator('.mud-popover-open .mud-list-item').first().click();
    const price = page.getByLabel(t('Cms.Product.Price'), { exact: false }).first();
    await price.fill(demo.product.price);
    await shot(page, 'product-price', page.locator('#section-sale .mud-input-control').filter({ has: price }), { height: 300 });
    if (isClothing) {
      await sizesOf(page);
      return;
    }
    const color = page.locator('#section-colors .mud-input-control');
    await color.nth(0).locator('input').fill(demo.product.color);
    await color.nth(1).locator('input').fill(demo.product.stock);
    await page.locator('#section-colors details').first().evaluate(e => e.open = false);
    await shot(page, 'product-colors', button(page, 'Cms.Product.AddColor'), { height: 340, at: 0.8 });
    await shot(page, 'product-publish', page.locator('[data-publish]'), { height: 180 });
  },
  async page => {
    await open(page, '/shop/shipping');
    await shot(page, 'shipping-list', link(page, 'Cms.Shipping.Add'), { height: 420, at: 0.2 });
    await page.locator('.item-list__item', { hasText: demo.shippingMethod }).locator('a').first().click();
    await shot(page, 'shipping-price', page.locator(`.mud-input-control:has(label:text-is("${t('Cms.Shipping.Price')}"))`).first(), { height: 300 });
    await open(page, '/shop/pages');
    await shot(page, 'pages-list', page.locator('.item-list__item', { hasText: demo.termsPage }).first(), { height: 380 });
    await page.locator('.item-list__item', { hasText: demo.termsPage }).first().locator('a').first().click();
    await page.locator('[contenteditable]').first().waitFor();
    await page.waitForTimeout(500);
    await page.locator('[contenteditable]').first().evaluate((editor, text) => {
      // Only on the screen: nothing is saved.
      const line = document.createElement('p');
      line.textContent = text;
      editor.prepend(line);
    }, demo.blank);
    await shot(page, 'page-blanks', page.locator('[contenteditable] p', { hasText: '[[' }).first(), { height: 280 });
  },
  async page => {
    await open(page, '/settings');
    await shot(page, 'settings-business', button(page, 'Cms.Image.Choose').first(), { height: 380 });
    await shot(page, 'settings-contact', page.locator('#section-contact'), { height: 480 });
    await open(page, '/shop/settings');
    await shot(page, 'settings-gateway', page.locator('#section-gateway .mud-input-control').first(), { height: 300 });
    await shot(page, 'settings-ordering', page.locator('#section-ordering .mud-switch'), { height: 260 });
    await open(page, '/announcement');
    await page.locator('textarea').first().fill(demo.announcement);
    await shot(page, 'announcement', page.locator('.mud-input-control').first(), { height: 300 });
  },
  async page => {
    await open(page, '/shop/discounts/new');
    await shot(page, 'discount-kinds', page.locator('.item-list__item').first(), { height: 420, at: 0.2 });
    await page.locator('.item-list__name a').first().click();
    await page.getByLabel(t('Cms.Discount.Name'), { exact: false }).first().fill(demo.discount);
    const amount = page.locator('.form-section', { has: page.getByRole('heading', { name: t('Cms.Discount.HowMuch') }) });
    await amount.locator('input[type=text]').first().fill(demo.percent);
    await shot(page, 'discount-amount', amount, { height: 420 });
    await open(page, '/users/new');
    await page.locator('.mud-input-control input').nth(0).fill(demo.staff.name);
    await page.locator('.mud-input-control input').nth(1).fill(demo.staff.mobile);
    await shot(page, 'staff-new', page.locator('.save-bar .mud-button-filled'), { height: 320, at: 0.85 });
  },
  async page => {
    await open(page, '/');
    await page.locator('.user-menu summary').click();
    await shot(page, 'account-menu', page.locator('.user-menu__panel a[href="/account"]'), { height: 260, bar: true });
    await open(page, '/account');
    await shot(page, 'account-password', button(page, 'Cms.ChangePassword.Submit'), { height: 460, at: 0.85 });
  },
];

if (isClothing) {
  lists.push(async page => {
    await open(page, '/shop/size-charts');
    await shot(page, 'size-chart-add', link(page, 'Cms.SizeCharts.Add'), { own: true });
    await link(page, 'Cms.SizeCharts.Add').click();
    await button(page, 'Cms.SizeChart.Example').click();
    await page.locator('.grid-table tbody tr').nth(1).waitFor();
    await shot(page, 'size-chart-rows', page.locator('.grid-frame'), { height: 560, own: true });
  });
}

const failures = [];
const wanted = lists.filter(list => only.length === 0 || only.some(name => list.toString().includes(`'${name}'`)));
await Promise.all(wanted.map(async list => {
  const context = await browser.newContext({ storageState: state, viewport: { width, height: 740 }, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
  context.setDefaultTimeout(8000);
  try {
    await list(await context.newPage());
  } catch (error) {
    failures.push(error.message.split('\n').slice(0, 4).join(' '));
  }
  await context.close();
}));
await browser.close();

const known = join(cms, 'Help/images.json');
const all = { ...JSON.parse(readFileSync(known, 'utf8')), ...sizes };
const lines = Object.keys(all).sort().map(name => `  ${JSON.stringify(name)}: ${JSON.stringify(all[name])}`);
writeFileSync(known, `{\n${lines.join(',\n')}\n}\n`);
console.log(`${Object.keys(sizes).length} pictures`);
if (failures.length > 0) {
  console.error(failures.join('\n'));
  process.exitCode = 1;
}

async function signIn() {
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.goto(`${url}/account/login`);
  await page.fill('#mobile', process.env.CMS_MOBILE);
  await page.fill('#password', process.env.CMS_PASSWORD);
  await page.click('.login__submit');
  await page.locator('#content').waitFor();
  const saved = await context.storageState();
  await context.close();
  return saved;
}

async function open(page, path) {
  await page.goto(url + path);
  await page.waitForLoadState('networkidle');
}

// The colours, the sizes and how many there are of each, in the form of a new product.
async function sizesOf(page) {
  await page.locator('#section-colors input').first().fill(demo.product.color);
  await page.locator('#section-colors details').first().evaluate(e => e.open = false);
  await page.locator('.size-adder input').fill(demo.product.sizes);
  await button(page, 'Cms.Garment.AddSize').click();
  const cells = page.locator('.grid-table input');
  await cells.nth(2).waitFor();
  for (const [index, stock] of demo.product.stocks.entries()) {
    await cells.nth(index).fill(stock);
  }
  await shot(page, 'product-colors', page.locator('.grid-frame'), { height: 480, at: 0.7 });
  await shot(page, 'size-chart-product', page.locator('#section-garment .mud-select').first(), { height: 260, own: true });
  const sewing = page.locator('#section-colors .mud-switch');
  await shot(page, 'sewn-switch', sewing, { height: 260, own: true });
  await sewing.click();
  await page.locator('.nested-fields').waitFor();
  await page.locator('.grid-table tbody input').last().fill(demo.product.capacity);
  await page.locator('.grid-frame').evaluate(e => e.scrollLeft = -e.scrollWidth);
  await shot(page, 'sewn-stock', page.locator('.grid-table tbody input').last(), { height: 260, own: true });
}

async function openOrder(page, index) {
  await open(page, '/shop/orders?queue=0&status=2');
  await page.locator('.content a[href^="/shop/orders/"]:not([href$="new"]):not([href$="tracking"])').nth(index).click();
  await page.locator('.order-next').waitFor();
}

function button(page, key) {
  return page.getByRole('button', { name: t(key), exact: true });
}

function link(page, key) {
  return page.getByRole('link', { name: t(key), exact: true });
}

// The part of the page around what has to be pressed, with a ring around that.
async function shot(page, name, target, { height = 240, at = 0.5, bar = false, own = false } = {}) {
  await target.waitFor();
  if (only.length > 0 && !only.includes(name)) return;
  await page.addStyleTag({ content: style + (bar ? '' : '.mud-appbar { display: none !important; }') });
  await target.evaluate((element, fixed) => {
    if (!element.closest('.save-bar, .mud-dialog, .mud-popover')) {
      document.querySelectorAll('.save-bar').forEach(e => e.style.visibility = 'hidden');
    }
    if (!fixed) element.scrollIntoView({ block: 'center' });
  }, bar);
  await page.waitForTimeout(300);
  const box = await target.boundingBox();
  // On its own layer, because the text editor does not keep what is added to its text.
  await page.evaluate(({ x, y, width, height }) => {
    const ring = document.body.appendChild(document.createElement('div'));
    ring.id = 'help-ring';
    Object.assign(ring.style, { left: `${x - 6}px`, top: `${y - 6}px`, width: `${width + 12}px`, height: `${height + 12}px` });
  }, box);
  const y = Math.max(0, Math.min(740 - height, box.y + box.height / 2 - height * at));
  const png = await page.screenshot({ clip: { x: 0, y, width, height } });
  await page.evaluate(() => {
    document.getElementById('help-ring').remove();
    document.querySelectorAll('.save-bar').forEach(e => e.style.visibility = '');
  });
  const webp = await converter.evaluate(async source => {
    const image = new Image();
    image.src = source;
    await image.decode();
    const canvas = document.createElement('canvas');
    [canvas.width, canvas.height] = [image.width, image.height];
    canvas.getContext('2d').drawImage(image, 0, 0);
    return canvas.toDataURL('image/webp', 0.8);
  }, `data:image/png;base64,${png.toString('base64')}`);
  // What only one kind of shop has needs no other version of its picture.
  const file = own ? name : name + ending;
  writeFileSync(join(cms, `wwwroot/help/${file}.webp`), Buffer.from(webp.split(',')[1], 'base64'));
  sizes[file] = { width, height };
}
