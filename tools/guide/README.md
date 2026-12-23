# Publishing the KSL guide

[Open the guide](https://turtlebotdev.github.io/KSL/). GitHub Pages serves the static files in `docs/` from the main branch. The site runs entirely in the browser, including search.

## Update the content

1. Edit the relevant section in the project README, API guide, flight manual or Tiny Drone instructions. Edit the API types and their comments in `Programs/ksl.d.ts`. The generator reads them with the TypeScript compiler.
2. From the repository root, use Node.js and Python 3.10 or later. Install the build dependencies once, preferably in a Python virtual environment.

```sh
npm ci --ignore-scripts
python -m pip install -r tools/guide/requirements.txt
python tools/guide/build.py
```

3. Preview locally with `python -m http.server 8000 --bind 127.0.0.1 --directory docs`. Check search, a symbol permalink and the Copy button.
4. Commit the updated source and generated `docs/index.html` together. GitHub Pages republishes changes on main.

The navigation and article ordering live in `build.py`. The layout lives in `template.html` and `docs/assets/`. Keep `docs/.nojekyll` in place so GitHub serves the generated files directly.
