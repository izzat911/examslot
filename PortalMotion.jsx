import { useRef, useCallback, useState, useEffect } from 'react';
import { useReducedMotion } from 'motion/react';

export function Popup({ title, children, onClose }) {
  const ref = useRef(null);
  const closing = useRef(false);
  useEffect(() => {
    const box = ref.current;
    box.showModal();
    return () => box.close();
  }, []);
  function close() {
    if (closing.current) return;
    closing.current = true;
    ref.current.classList.add('leaving');
    setTimeout(
      onClose,
      window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 155,
    );
  }
  return (
    <dialog
      ref={ref}
      className="office portal-popup"
      aria-label={title}
      onCancel={(e) => {
        e.preventDefault();
        close();
      }}
    >
      <div className="line">
        <small>EXAMSLOT</small>
        <button aria-label="Close" onClick={close}>
          ×
        </button>
      </div>
      <h2>{title}</h2>
      {children}
    </dialog>
  );
}

export function useHorizontal(ready = true) {
  const reduceMotion = useReducedMotion();
  const trackRef = useRef(null),
    wheelLockRef = useRef(-Infinity),
    scrollAnimRef = useRef(0);
  const [activePanel, setActivePanel] = useState(0);
  useEffect(() => () => cancelAnimationFrame(scrollAnimRef.current), []);
  const cancelHorizontalGlide = useCallback(() => {
    if (scrollAnimRef.current) {
      cancelAnimationFrame(scrollAnimRef.current);
      scrollAnimRef.current = 0;
    }
    if (trackRef.current) {
      trackRef.current.style.scrollSnapType = '';
    }
  }, []);

  const scrollToPanel = useCallback(
    (index) => {
      const track = trackRef.current;
      if (!track) return;
      const clamped = Math.max(0, Math.min(2, index));
      const targetLeft = clamped * track.clientWidth;

      if (reduceMotion) {
        cancelHorizontalGlide();
        track.scrollLeft = targetLeft;
        setActivePanel(clamped);
        return;
      }

      if (scrollAnimRef.current) {
        cancelAnimationFrame(scrollAnimRef.current);
        scrollAnimRef.current = 0;
      }

      const startLeft = track.scrollLeft;
      const delta = targetLeft - startLeft;
      if (Math.abs(delta) < 1) {
        track.style.scrollSnapType = '';
        setActivePanel(clamped);
        return;
      }

      track.style.scrollSnapType = 'none';
      const duration = 640;
      const startTime = performance.now();
      const easeOutQuart = (t) => 1 - Math.pow(1 - t, 4);

      const step = (now) => {
        const progress = Math.min(1, (now - startTime) / duration);
        track.scrollLeft = startLeft + delta * easeOutQuart(progress);
        if (progress < 1) {
          scrollAnimRef.current = requestAnimationFrame(step);
        } else {
          scrollAnimRef.current = 0;
          track.scrollLeft = targetLeft;
          track.style.scrollSnapType = '';
          setActivePanel(clamped);
        }
      };

      scrollAnimRef.current = requestAnimationFrame(step);
    },
    [reduceMotion, cancelHorizontalGlide],
  );

  useEffect(() => {
    const track = trackRef.current;
    if (!track) return undefined;

    const onScroll = () => {
      const width = track.clientWidth || 1;
      const idx = Math.round(track.scrollLeft / width);
      setActivePanel(Math.max(0, Math.min(2, idx)));
    };

    track.addEventListener('scroll', onScroll, { passive: true });
    track.addEventListener('pointerdown', cancelHorizontalGlide, {
      passive: true,
    });
    track.addEventListener('touchstart', cancelHorizontalGlide, {
      passive: true,
    });
    return () => {
      track.removeEventListener('scroll', onScroll);
      track.removeEventListener('pointerdown', cancelHorizontalGlide);
      track.removeEventListener('touchstart', cancelHorizontalGlide);
    };
  }, [cancelHorizontalGlide, ready]);

  useEffect(() => {
    const track = trackRef.current;
    if (!track) return undefined;

    const onWheel = (e) => {
      if (e.ctrlKey || document.querySelector('dialog[open]')) return;
      const absX = Math.abs(e.deltaX);
      const absY = Math.abs(e.deltaY);
      if (absX < 4 && absY < 4) return;

      // Let native horizontal trackpad swipes glide smoothly if primarily horizontal
      if (absX > absY) {
        cancelHorizontalGlide();
        return;
      }

      const scroller = e.target.closest?.('.panel-scroll');
      if (scroller) {
        const canScrollDown =
          e.deltaY > 0 &&
          scroller.scrollTop + scroller.clientHeight <
            scroller.scrollHeight - 2;
        const canScrollUp = e.deltaY < 0 && scroller.scrollTop > 2;
        if (canScrollDown || canScrollUp) {
          return;
        }
      }

      e.preventDefault();
      const now = performance.now();
      if (now - wheelLockRef.current < 680) return;
      wheelLockRef.current = now;

      const width = track.clientWidth || 1;
      const current = Math.round(track.scrollLeft / width);
      const next = e.deltaY > 0 ? current + 1 : current - 1;
      scrollToPanel(next);
    };

    const onKeyDown = (e) => {
      if (document.querySelector('dialog[open]')) return;
      if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft') return;
      const tag = document.activeElement?.tagName;
      if (
        tag === 'INPUT' ||
        tag === 'TEXTAREA' ||
        tag === 'SELECT' ||
        document.activeElement?.isContentEditable
      ) {
        return;
      }
      e.preventDefault();
      const width = track.clientWidth || 1;
      const current = Math.round(track.scrollLeft / width);
      scrollToPanel(e.key === 'ArrowRight' ? current + 1 : current - 1);
    };

    track.addEventListener('wheel', onWheel, { passive: false });
    window.addEventListener('keydown', onKeyDown);
    return () => {
      track.removeEventListener('wheel', onWheel);
      window.removeEventListener('keydown', onKeyDown);
    };
  }, [scrollToPanel, cancelHorizontalGlide, ready]);

  return { activePanel, trackRef, scrollToPanel, reduceMotion };
}
