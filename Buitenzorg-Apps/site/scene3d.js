/* ==========================================================================
   Buitenzorg Apps — Interactive 3D Botanical Crystal & 39-App Constellation
   Three.js WebGL Engine with Automatic Pure-JS 3D Canvas2D Fallback
   ========================================================================== */

const canvas = document.getElementById('hero3dCanvas');

if (canvas) {
  const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  const pointer = { x: 0, y: 0, tx: 0, ty: 0 };
  let isVisible = true;
  let themeIsLight = document.documentElement.dataset.theme === 'light';

  window.addEventListener('pointermove', (e) => {
    const nx = (e.clientX / window.innerWidth) * 2 - 1;
    const ny = (e.clientY / window.innerHeight) * 2 - 1;
    pointer.tx = nx;
    pointer.ty = ny;
  }, { passive: true });

  document.addEventListener('visibilitychange', () => {
    isVisible = !document.hidden;
  });

  // Pause rendering when hero section leaves viewport for crisp 60fps scrolling
  const heroEl = document.getElementById('top');
  let heroInView = true;
  if (heroEl && 'IntersectionObserver' in window) {
    const io = new IntersectionObserver((entries) => {
      heroInView = entries[0]?.isIntersecting ?? true;
    }, { threshold: 0.02 });
    io.observe(heroEl);
  }

  let onThemeSync = null;
  window.addEventListener('buitenzorg-theme', (e) => {
    themeIsLight = (e.detail?.theme || document.documentElement.dataset.theme) === 'light';
    if (onThemeSync) onThemeSync(themeIsLight);
  });

  // Golden-spiral distribution for the 39 Buitenzorg OS app constellation nodes
  function buildAppNodes(count = 39) {
    const nodes = [];
    const goldenAngle = Math.PI * (3 - Math.sqrt(5));
    const palette = [0x10b981, 0x38bdf8, 0xf59e0b]; // Work, Learn, Play pillars
    for (let i = 0; i < count; i++) {
      const y = 1 - (i / (count - 1)) * 2;
      const radiusAtY = Math.sqrt(Math.max(0, 1 - y * y));
      const theta = goldenAngle * i;
      const shellR = 2.55 + (i % 3) * 0.62;
      nodes.push({
        x: Math.cos(theta) * radiusAtY * shellR,
        y: y * shellR * 0.88,
        z: Math.sin(theta) * radiusAtY * shellR,
        color: palette[i % 3],
        size: i < 5 ? 0.095 : 0.055,
        phase: i * 0.42
      });
    }
    return nodes;
  }

  async function initThreeScene() {
    const THREE = await import('https://unpkg.com/three@0.169.0/build/three.module.js');

    const renderer = new THREE.WebGLRenderer({
      canvas,
      antialias: true,
      alpha: true,
      powerPreference: 'high-performance'
    });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));

    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(46, 1, 0.1, 100);
    camera.position.set(0, 0.15, 8.6);

    const root = new THREE.Group();
    scene.add(root);

    // Lighting — Botanical Emerald, Sky Cyan & Warm Gold Rim
    const ambient = new THREE.AmbientLight(0xdbeafe, themeIsLight ? 1.15 : 0.65);
    scene.add(ambient);

    const keyLight = new THREE.DirectionalLight(0x34d399, 2.2);
    keyLight.position.set(5, 6, 6);
    scene.add(keyLight);

    const rimLight = new THREE.PointLight(0x38bdf8, 4.2, 24);
    rimLight.position.set(-5.5, -2.5, 4.5);
    scene.add(rimLight);

    const goldLight = new THREE.PointLight(0xf59e0b, 3.0, 20);
    goldLight.position.set(3.8, -4.2, 3.2);
    scene.add(goldLight);

    // Central Faceted Buitenzorg Obsidian-Emerald Crystal
    const crystalGeo = new THREE.IcosahedronGeometry(1.42, 1);
    const crystalMat = new THREE.MeshPhysicalMaterial({
      color: themeIsLight ? 0x059669 : 0x0b3b36,
      emissive: themeIsLight ? 0x047857 : 0x064e3b,
      emissiveIntensity: themeIsLight ? 0.25 : 0.55,
      metalness: 0.45,
      roughness: 0.18,
      clearcoat: 1.0,
      clearcoatRoughness: 0.12,
      flatShading: true,
      transparent: true,
      opacity: themeIsLight ? 0.55 : 0.78
    });
    const crystalMesh = new THREE.Mesh(crystalGeo, crystalMat);
    root.add(crystalMesh);

    // Outer Geodesic Lattice Cage
    const cageGeo = new THREE.IcosahedronGeometry(1.86, 1);
    const cageEdges = new THREE.EdgesGeometry(cageGeo);
    const cageMat = new THREE.LineBasicMaterial({
      color: 0x38bdf8,
      transparent: true,
      opacity: themeIsLight ? 0.34 : 0.28
    });
    const cageLines = new THREE.LineSegments(cageEdges, cageMat);
    root.add(cageLines);

    // Inner Glowing Core Octahedron
    const coreMesh = new THREE.Mesh(
      new THREE.OctahedronGeometry(0.62, 0),
      new THREE.MeshBasicMaterial({
        color: 0xf59e0b,
        wireframe: true,
        transparent: true,
        opacity: themeIsLight ? 0.48 : 0.6
      })
    );
    root.add(coreMesh);

    // Dual Gyroscopic Orbital Rings
    const ring1Mat = new THREE.MeshBasicMaterial({
      color: 0x10b981,
      transparent: true,
      opacity: themeIsLight ? 0.36 : 0.42
    });
    const ring1 = new THREE.Mesh(new THREE.TorusGeometry(2.65, 0.016, 10, 110), ring1Mat);
    ring1.rotation.set(Math.PI * 0.34, Math.PI * 0.14, 0);
    root.add(ring1);

    const ring2Mat = new THREE.MeshBasicMaterial({
      color: 0xf59e0b,
      transparent: true,
      opacity: themeIsLight ? 0.28 : 0.32
    });
    const ring2 = new THREE.Mesh(new THREE.TorusGeometry(3.38, 0.013, 10, 120), ring2Mat);
    ring2.rotation.set(-Math.PI * 0.26, Math.PI * 0.38, Math.PI * 0.1);
    root.add(ring2);

    // 39 App Constellation Nodes + Connecting Filaments
    const nodesData = buildAppNodes(39);
    const nodeGroup = new THREE.Group();
    const nodeMeshes = [];
    const sphereGeo = new THREE.SphereGeometry(1, 12, 12);

    for (const nd of nodesData) {
      const mat = new THREE.MeshBasicMaterial({
        color: nd.color,
        transparent: true,
        opacity: themeIsLight ? 0.85 : 0.92
      });
      const mesh = new THREE.Mesh(sphereGeo, mat);
      mesh.scale.setScalar(nd.size);
      mesh.position.set(nd.x, nd.y, nd.z);
      mesh.userData = { base: new THREE.Vector3(nd.x, nd.y, nd.z), phase: nd.phase };
      nodeGroup.add(mesh);
      nodeMeshes.push(mesh);
    }
    root.add(nodeGroup);

    // Constellation Edges connecting close app nodes
    const lineCoords = [];
    for (let i = 0; i < nodesData.length; i++) {
      for (let j = i + 1; j < nodesData.length; j++) {
        const dx = nodesData[i].x - nodesData[j].x;
        const dy = nodesData[i].y - nodesData[j].y;
        const dz = nodesData[i].z - nodesData[j].z;
        const dist = Math.hypot(dx, dy, dz);
        if (dist < 2.25) {
          lineCoords.push(
            nodesData[i].x, nodesData[i].y, nodesData[i].z,
            nodesData[j].x, nodesData[j].y, nodesData[j].z
          );
        }
      }
    }
    const edgeGeo = new THREE.BufferGeometry();
    edgeGeo.setAttribute('position', new THREE.Float32BufferAttribute(lineCoords, 3));
    const edgeMat = new THREE.LineBasicMaterial({
      color: 0x38bdf8,
      transparent: true,
      opacity: themeIsLight ? 0.16 : 0.14
    });
    const constellationEdges = new THREE.LineSegments(edgeGeo, edgeMat);
    nodeGroup.add(constellationEdges);

    // Soft Deep-Space Botanical Dust Particles
    const dustCount = window.innerWidth < 768 ? 90 : 180;
    const dustPos = new Float32Array(dustCount * 3);
    for (let i = 0; i < dustCount; i++) {
      dustPos[i * 3] = (Math.random() - 0.5) * 18;
      dustPos[i * 3 + 1] = (Math.random() - 0.5) * 12;
      dustPos[i * 3 + 2] = (Math.random() - 0.5) * 10 - 2;
    }
    const dustGeo = new THREE.BufferGeometry();
    dustGeo.setAttribute('position', new THREE.BufferAttribute(dustPos, 3));
    const dustMat = new THREE.PointsMaterial({
      color: themeIsLight ? 0x059669 : 0x7dd3fc,
      size: 0.045,
      transparent: true,
      opacity: themeIsLight ? 0.35 : 0.45
    });
    const dust = new THREE.Points(dustGeo, dustMat);
    scene.add(dust);

    onThemeSync = (isLight) => {
      crystalMat.color.setHex(isLight ? 0x059669 : 0x0b3b36);
      crystalMat.emissive.setHex(isLight ? 0x047857 : 0x064e3b);
      crystalMat.opacity = isLight ? 0.52 : 0.78;
      cageMat.opacity = isLight ? 0.34 : 0.28;
      edgeMat.opacity = isLight ? 0.16 : 0.14;
      dustMat.color.setHex(isLight ? 0x059669 : 0x7dd3fc);
      ambient.intensity = isLight ? 1.15 : 0.65;
    };

    function resize() {
      const rect = canvas.parentElement?.getBoundingClientRect();
      const w = Math.max(320, rect ? rect.width : window.innerWidth);
      const h = Math.max(400, rect ? rect.height : window.innerHeight);
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h, false);

      // Shift 3D centerpiece slightly right on desktop to frame the floating 3D showcase
      if (w >= 1024) {
        root.position.set(2.05, 0.05, 0);
        root.scale.setScalar(1.0);
      } else {
        root.position.set(0, 0.35, -0.8);
        root.scale.setScalar(0.8);
      }
    }
    resize();
    window.addEventListener('resize', resize, { passive: true });

    const clock = new THREE.Clock();
    function animate() {
      requestAnimationFrame(animate);
      if (!isVisible || !heroInView) return;

      const t = clock.getElapsedTime();
      pointer.x += (pointer.tx - pointer.x) * 0.045;
      pointer.y += (pointer.ty - pointer.y) * 0.045;

      const speed = reducedMotion ? 0 : 1;

      root.rotation.y = t * 0.11 * speed + pointer.x * 0.42;
      root.rotation.x = Math.sin(t * 0.25 * speed) * 0.08 + pointer.y * 0.25;

      crystalMesh.rotation.y = -t * 0.19 * speed;
      crystalMesh.rotation.x = t * 0.13 * speed;

      cageLines.rotation.y = t * 0.09 * speed;
      cageLines.rotation.z = -t * 0.07 * speed;

      coreMesh.rotation.x = -t * 0.42 * speed;
      coreMesh.rotation.y = t * 0.55 * speed;

      ring1.rotation.z = t * 0.22 * speed;
      ring2.rotation.z = -t * 0.16 * speed;

      if (!reducedMotion) {
        for (let i = 0; i < nodeMeshes.length; i++) {
          const m = nodeMeshes[i];
          const b = m.userData.base;
          const ph = m.userData.phase;
          const pulse = 1 + Math.sin(t * 1.4 + ph) * 0.035;
          m.position.set(b.x * pulse, b.y * pulse, b.z * pulse);
        }
      }

      dust.rotation.y = -t * 0.025 * speed + pointer.x * 0.08;
      renderer.render(scene, camera);
    }

    renderer.render(scene, camera);
    animate();
  }

  // Pure-JS 3D Perspective Canvas2D Fallback (guarantees 3D visuals even offline / no WebGL)
  function initCanvas2DFallback() {
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const nodes = buildAppNodes(39);
    const phi = (1 + Math.sqrt(5)) / 2;
    const icoVerts = [
      [-1, phi, 0], [1, phi, 0], [-1, -phi, 0], [1, -phi, 0],
      [0, -1, phi], [0, 1, phi], [0, -1, -phi], [0, 1, -phi],
      [phi, 0, -1], [phi, 0, 1], [-phi, 0, -1], [-phi, 0, 1]
    ].map(([x, y, z]) => {
      const len = Math.hypot(x, y, z);
      return [x / len * 1.6, y / len * 1.6, z / len * 1.6];
    });
    const icoEdges = [];
    for (let i = 0; i < icoVerts.length; i++) {
      for (let j = i + 1; j < icoVerts.length; j++) {
        const d = Math.hypot(
          icoVerts[i][0] - icoVerts[j][0],
          icoVerts[i][1] - icoVerts[j][1],
          icoVerts[i][2] - icoVerts[j][2]
        );
        if (d < 1.85) icoEdges.push([i, j]);
      }
    }

    let width = 1280;
    let height = 720;
    function resize() {
      const rect = canvas.parentElement?.getBoundingClientRect();
      const dpr = Math.min(window.devicePixelRatio || 1, 2);
      width = Math.max(320, rect ? rect.width : window.innerWidth);
      height = Math.max(400, rect ? rect.height : window.innerHeight);
      canvas.width = Math.round(width * dpr);
      canvas.height = Math.round(height * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    }
    resize();
    window.addEventListener('resize', resize, { passive: true });

    const colorMap = { 0x10b981: '#10b981', 0x38bdf8: '#38bdf8', 0xf59e0b: '#f59e0b' };
    let start = performance.now();

    function project(x, y, z, rx, ry, cx, cy, scale) {
      const cosy = Math.cos(ry), siny = Math.sin(ry);
      const x1 = x * cosy - z * siny;
      const z1 = x * siny + z * cosy;
      const cosx = Math.cos(rx), sinx = Math.sin(rx);
      const y2 = y * cosx - z1 * sinx;
      const z2 = y * sinx + z1 * cosx;
      const fov = 7.6 / (7.6 + z2);
      return { sx: cx + x1 * scale * fov, sy: cy + y2 * scale * fov, z: z2, fov };
    }

    function draw(now) {
      requestAnimationFrame(draw);
      if (!isVisible || !heroInView) return;

      const t = reducedMotion ? 0.6 : (now - start) * 0.001;
      pointer.x += (pointer.tx - pointer.x) * 0.05;
      pointer.y += (pointer.ty - pointer.y) * 0.05;

      ctx.clearRect(0, 0, width, height);
      const cx = width >= 1024 ? width * 0.72 : width * 0.5;
      const cy = height * 0.52;
      const scale = Math.min(width, height) * 0.135;
      const ry = t * 0.24 + pointer.x * 0.5;
      const rx = Math.sin(t * 0.3) * 0.15 + pointer.y * 0.32;

      // Central wireframe crystal
      const pIco = icoVerts.map(([x, y, z]) => project(x, y, z, rx * 1.1, -ry * 1.2, cx, cy, scale));
      ctx.strokeStyle = themeIsLight ? 'rgba(5, 150, 105, 0.35)' : 'rgba(56, 189, 248, 0.32)';
      ctx.lineWidth = 1.1;
      ctx.beginPath();
      for (const [a, b] of icoEdges) {
        ctx.moveTo(pIco[a].sx, pIco[a].sy);
        ctx.lineTo(pIco[b].sx, pIco[b].sy);
      }
      ctx.stroke();

      // 39 Constellation nodes + filaments
      const pNodes = nodes.map((nd) => ({
        ...project(nd.x, nd.y, nd.z, rx, ry, cx, cy, scale),
        color: colorMap[nd.color] || '#10b981',
        r: nd.size * 52
      }));

      ctx.strokeStyle = themeIsLight ? 'rgba(2, 132, 199, 0.14)' : 'rgba(56, 189, 248, 0.12)';
      ctx.lineWidth = 0.9;
      ctx.beginPath();
      for (let i = 0; i < nodes.length; i++) {
        for (let j = i + 1; j < nodes.length; j++) {
          const d = Math.hypot(nodes[i].x - nodes[j].x, nodes[i].y - nodes[j].y, nodes[i].z - nodes[j].z);
          if (d < 2.2) {
            ctx.moveTo(pNodes[i].sx, pNodes[i].sy);
            ctx.lineTo(pNodes[j].sx, pNodes[j].sy);
          }
        }
      }
      ctx.stroke();

      pNodes.sort((a, b) => b.z - a.z);
      for (const pn of pNodes) {
        ctx.beginPath();
        ctx.fillStyle = pn.color;
        ctx.globalAlpha = Math.max(0.25, Math.min(0.95, pn.fov * 0.85));
        ctx.arc(pn.sx, pn.sy, Math.max(1.8, pn.r * pn.fov), 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.globalAlpha = 1;
    }

    requestAnimationFrame(draw);
  }

  initThreeScene().catch(() => {
    initCanvas2DFallback();
  });
}
