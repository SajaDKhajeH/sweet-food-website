# Pictures of the help

`capture.mjs` takes the pictures in `src/Orak.Web.Cms/wwwroot/help/` and writes their sizes to `src/Orak.Web.Cms/Help/images.json`. Run it again when a screen in a picture has changed. The words on the buttons are read from `SharedResource.resx`, what is typed into the forms from `demo.json`.

It needs Node.js with Playwright, a CMS that runs, and a **demo shop on your own machine**: published products (at least one with two images), shipping methods, the starter pages, and two orders that are paid and not yet prepared. It ships the first order and cancels the second one, so new ones are needed for every full run. Never run it against a real shop.

```bash
export NODE_PATH=$(npm root -g) CMS_MOBILE=<mobile of the owner> CMS_PASSWORD=<password>
export CMS_URL=http://cms.orak.localhost:5001     # the default
node tools/panel-help/capture.mjs                 # all pictures
node tools/panel-help/capture.mjs quick-edit      # one, by its name in the topic
```

A shop that sells no fabric gets its own version of the pictures that would show some, named `<name>-general`; the panel takes it when it is there. `demo-general.json` lists them. They need a second demo shop, made with "no" to the question about fabric, with one paid order:

```bash
CMS_SHOP=general node tools/panel-help/capture.mjs
```

A shop for clothes has its own ones, `<name>-clothing`, and those that only it has, without an ending. `demo-clothing.json` lists them. They need a demo shop of that kind with a product found by "پالتو" that has two images, and one paid order whose first line is a ready size:

```bash
CMS_SHOP=clothing node tools/panel-help/capture.mjs
```

Look at every new picture before it is committed: no real name, number or address may be in it.
