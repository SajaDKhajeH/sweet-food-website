/*! Contains Tiptap (https://tiptap.dev) and ProseMirror (https://prosemirror.net), both under the MIT license. */
import { Editor } from "@tiptap/core";
import Image from "@tiptap/extension-image";
import StarterKit from "@tiptap/starter-kit";

const commands = {
  h2: { run: (c) => c.toggleHeading({ level: 2 }), active: (e) => e.isActive("heading", { level: 2 }) },
  h3: { run: (c) => c.toggleHeading({ level: 3 }), active: (e) => e.isActive("heading", { level: 3 }) },
  bold: { run: (c) => c.toggleBold(), active: (e) => e.isActive("bold") },
  italic: { run: (c) => c.toggleItalic(), active: (e) => e.isActive("italic") },
  underline: { run: (c) => c.toggleUnderline(), active: (e) => e.isActive("underline") },
  bulletList: { run: (c) => c.toggleBulletList(), active: (e) => e.isActive("bulletList") },
  orderedList: { run: (c) => c.toggleOrderedList(), active: (e) => e.isActive("orderedList") },
  blockquote: { run: (c) => c.toggleBlockquote(), active: (e) => e.isActive("blockquote") },
  clear: { run: (c) => c.unsetAllMarks().clearNodes() },
};

// "example.ir" means a web address; a path of the site, a phone number and the like are left as they are.
function toHref(text) {
  const address = text.trim();
  return address === "" || /^(https?:|tel:|mailto:|\/|#)/i.test(address) ? address : `https://${address}`;
}

// Only images of the media library: the server removes any other, so the editor does not show it in the first place.
const LibraryImage = Image.extend({
  parseHTML: () => [{ tag: 'img[src^="/media/"]' }],
  addInputRules: () => [],
});

/** Takes over a RichTextEditor component. The server sanitizes whatever read() returns. */
export function create(root, html, label) {
  const linkRow = root.querySelector("[data-link-row]");
  const linkInput = linkRow.querySelector("input");
  const linkButton = root.querySelector("[data-link]");
  const buttons = [...root.querySelectorAll("[data-command]")];

  const editor = new Editor({
    element: root.querySelector("[data-content]"),
    content: html,
    injectCSS: false,
    editorProps: { attributes: { role: "textbox", "aria-multiline": "true", "aria-label": label } },
    extensions: [
      StarterKit.configure({
        heading: { levels: [2, 3] },
        code: false,
        codeBlock: false,
        horizontalRule: false,
        strike: false,
        link: { openOnClick: false, protocols: ["tel", "mailto"], HTMLAttributes: { rel: null, target: null } },
      }),
      LibraryImage,
    ],
    onTransaction: ({ editor }) => showState(editor),
  });

  function showState(current) {
    for (const button of buttons) {
      const { active } = commands[button.dataset.command];
      if (active) {
        button.setAttribute("aria-pressed", String(active(current)));
      }
    }
    linkButton.setAttribute("aria-pressed", String(current.isActive("link")));
  }

  function closeLinkRow() {
    linkRow.hidden = true;
    linkButton.setAttribute("aria-expanded", "false");
  }

  function applyLink(href) {
    const chain = editor.chain().focus().extendMarkRange("link");
    if (href === "") {
      chain.unsetLink().run();
    } else if (editor.state.selection.empty && !editor.isActive("link")) {
      // The space ends the link, so that typing goes on outside it.
      chain
        .insertContent([{ type: "text", text: href, marks: [{ type: "link", attrs: { href } }] }, { type: "text", text: " " }])
        .unsetMark("link")
        .run();
    } else {
      chain.setLink({ href }).run();
    }
    closeLinkRow();
  }

  // A mouse on the toolbar must not take the focus, and with it the selection, away from the text.
  root.querySelector("[role=group]").addEventListener("mousedown", (event) => event.preventDefault());

  // Blazor would follow a link of the site and leave the form.
  editor.view.dom.addEventListener("click", (event) => {
    if (event.target.closest("a")) {
      event.preventDefault();
    }
  });

  for (const button of buttons) {
    button.addEventListener("click", () => commands[button.dataset.command].run(editor.chain().focus()).run());
  }

  linkButton.addEventListener("click", () => {
    if (!linkRow.hidden) {
      closeLinkRow();
      return;
    }
    linkInput.value = editor.getAttributes("link").href ?? "";
    linkRow.hidden = false;
    linkButton.setAttribute("aria-expanded", "true");
    linkInput.focus();
  });
  linkRow.querySelector("[data-link-apply]").addEventListener("click", () => applyLink(toHref(linkInput.value)));
  linkRow.querySelector("[data-link-remove]").addEventListener("click", () => applyLink(""));
  linkInput.addEventListener("keydown", (event) => {
    if (event.key === "Enter") {
      // The editor sits inside a form.
      event.preventDefault();
      applyLink(toHref(linkInput.value));
    } else if (event.key === "Escape") {
      closeLinkRow();
      editor.commands.focus();
    }
  });
  showState(editor);

  return {
    // As a stream: a long text does not fit into one message of the circuit. An empty one is "<p></p>", never "",
    // because Blazor refuses a stream without content.
    read: (maxLength) => new TextEncoder().encode(editor.getHTML().slice(0, maxLength + 1)),
    // After the selection, which an image must not replace.
    insertImage: (src, alt, width, height) => {
      editor.chain().focus().insertContentAt(editor.state.selection.to, { type: "image", attrs: { src, alt, width, height } }).run();

      // On to the text behind it: the image is selected now, and the next letter would replace it.
      editor.commands.setTextSelection(editor.state.selection.to + 1);
    },
    destroy: () => editor.destroy(),
  };
}
