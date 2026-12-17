# Local schema editor

Instance maintainers edit [catalog.json](src/content/catalog.json) with Keystatic.
The editor is separate from the public Astro client. Keep it on loopback.

1. With Node 24, install dependencies in this directory and run the dev script.
2. Open [Keystatic](http://127.0.0.1:4322/keystatic). Edit the tables singleton and save.
3. Review the JSON change. Set `Catalog__Path` to the JSON file and restart, or rebuild the image to embed it.

Use lowercase keys starting with a letter. The first field is required text.
For references, enter the target table key. Required links must have no cycles.
[Version rules](../../contracts/catalog.md) · [Status](STATUS.md) · [Home](../../README.md)

[Advertising previews](../web/AD-PREVIEW.md) use a separate singleton. Saving it does not change catalog versions.
