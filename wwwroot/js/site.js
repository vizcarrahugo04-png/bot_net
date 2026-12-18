// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

const parallaxScene = document.querySelector('[data-parallax-scene]');

if (parallaxScene && !window.matchMedia('(prefers-reduced-motion: reduce)').matches && window.matchMedia('(pointer: fine)').matches) {
  const layers = parallaxScene.querySelectorAll('[data-parallax]');
  let frameRequested = false;
  let pointerX = 0;
  let pointerY = 0;

  const renderParallax = () => {
    frameRequested = false;
    const bounds = parallaxScene.getBoundingClientRect();
    const x = (pointerX - (bounds.left + bounds.width / 2)) / bounds.width;
    const y = (pointerY - (bounds.top + bounds.height / 2)) / bounds.height;

    layers.forEach(layer => {
      const depth = Number(layer.dataset.parallax) || 0;
      const offsetX = x * depth * 32;
      const offsetY = y * depth * 24;
      layer.style.setProperty('--parallax-x', `${offsetX}px`);
      layer.style.setProperty('--parallax-y', `${offsetY}px`);
    });
  };

  parallaxScene.addEventListener('pointermove', event => {
    pointerX = event.clientX;
    pointerY = event.clientY;
    if (!frameRequested) {
      frameRequested = true;
      window.requestAnimationFrame(renderParallax);
    }
  });

  parallaxScene.addEventListener('pointerleave', () => {
    layers.forEach(layer => {
      layer.style.setProperty('--parallax-x', '0px');
      layer.style.setProperty('--parallax-y', '0px');
    });
  });
}

// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.
