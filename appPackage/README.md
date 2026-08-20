# Teams package

Replace every `${{...}}` placeholder in `manifest.json`, including approved
developer website, privacy-policy, and terms-of-use URLs. Then zip the manifest
with `color.png` and `outline.png` at the archive root.

The sample intentionally supports only `personal` chat. Posting delegated
Fabric results to a shared group or channel could expose data to members who
don't have the sender's Fabric permissions.
