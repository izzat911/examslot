import { Fragment, useEffect, useMemo, useRef, useState } from 'react';
import './GhostType.css';

function renderMultiline(str) {
  if (!str) return null;
  const parts = String(str).split('\n');
  return parts.map((part, idx) => (
    <Fragment key={idx}>
      {idx > 0 && (
        <>
          <br className="ghost-type__br" />
          <span className="ghost-type__br-space" aria-hidden="true">
            {' '}
          </span>
        </>
      )}
      {part}
    </Fragment>
  ));
}

function tokenizeGhost(str) {
  // Split into whitespace-preserving chunks (newlines + words) so ghost text streams naturally
  return String(str).match(/\n|\s*[^\s\n]+/g) || [];
}

/**
 * GhostType — A headline that writes itself with AI-style ghost completions.
 * Adapts the React Bits Pro Ghost Type interaction pattern for plain CSS React apps.
 */
export default function GhostType({
  text = 'Build anything',
  completions = [' with a single prompt.'],
  as = 'h2',
  textColor,
  accentColor = '#8B5CF6',
  ghostOpacity = 0.38,
  fontFamily,
  fontSize,
  fontWeight,
  lineHeight,
  letterSpacing,
  align = 'left',
  typeSpeed = 54,
  streamSpeed = 95,
  thinkDelay = 300,
  acceptDelay = 460,
  holdDelay = 4200,
  loop = true,
  active = true,
  className = '',
  style,
  ...rest
}) {
  const safeCompletions = useMemo(
    () =>
      Array.isArray(completions) && completions.length > 0 ? completions : [''],
    [completions],
  );

  const [reduceMotion, setReduceMotion] = useState(() =>
    typeof window !== 'undefined'
      ? Boolean(
          window.matchMedia?.('(prefers-reduced-motion: reduce)')?.matches,
        )
      : false,
  );

  useEffect(() => {
    const mq = window.matchMedia?.('(prefers-reduced-motion: reduce)');
    if (!mq) return undefined;
    const onChange = (e) => setReduceMotion(e.matches);
    mq.addEventListener?.('change', onChange);
    return () => mq.removeEventListener?.('change', onChange);
  }, []);

  // Animation states:
  // 'typing'    -> typing `text` char-by-char
  // 'thinking'  -> brief pause with blinking caret before ghost text appears
  // 'streaming' -> streaming ghost completion word-by-word
  // 'accepting' -> accent highlight sweep locking the ghost completion in
  // 'holding'   -> full headline displayed cleanly
  // 'selecting' -> brief accent selection wash before cycling next suggestion
  const [phase, setPhase] = useState(reduceMotion ? 'holding' : 'typing');
  const [typedLen, setTypedLen] = useState(reduceMotion ? text.length : 0);
  const [compIndex, setCompIndex] = useState(0);
  const [ghostTokensShown, setGhostTokensShown] = useState(
    reduceMotion ? 999 : 0,
  );
  const timersRef = useRef([]);

  const clearTimers = () => {
    timersRef.current.forEach((id) => clearTimeout(id));
    timersRef.current = [];
  };

  useEffect(() => {
    clearTimers();

    if (reduceMotion || !active) {
      setTypedLen(text.length);
      setCompIndex(0);
      setGhostTokensShown(tokenizeGhost(safeCompletions[0] || '').length);
      setPhase('holding');
      return clearTimers;
    }

    let cancelled = false;
    const schedule = (fn, ms) => {
      const id = setTimeout(() => {
        if (!cancelled) fn();
      }, ms);
      timersRef.current.push(id);
    };

    const runSuggestion = (idx) => {
      const target = safeCompletions[idx] || '';
      const tokens = tokenizeGhost(target);
      setCompIndex(idx);
      setGhostTokensShown(0);
      setPhase('thinking');

      const streamNext = (tokenIdx) => {
        if (tokenIdx <= tokens.length) {
          setPhase('streaming');
          setGhostTokensShown(tokenIdx);
          if (tokenIdx < tokens.length) {
            const jitter = Math.round(
              (Math.sin(tokenIdx * 2.1) * 0.22 + 1) * streamSpeed,
            );
            schedule(() => streamNext(tokenIdx + 1), jitter);
          } else {
            // Wait acceptDelay, then run the accent accept sweep
            schedule(() => {
              setPhase('accepting');
              schedule(() => {
                setPhase('holding');
                if (loop) {
                  schedule(() => {
                    setPhase('selecting');
                    schedule(() => {
                      const nextIdx = (idx + 1) % safeCompletions.length;
                      runSuggestion(nextIdx);
                    }, 360);
                  }, holdDelay);
                }
              }, 520);
            }, acceptDelay);
          }
        }
      };

      schedule(() => streamNext(1), thinkDelay);
    };

    // Start fresh typing from character 0 when becoming active
    setTypedLen(0);
    setCompIndex(0);
    setGhostTokensShown(0);
    setPhase('typing');

    const typeNext = (charIdx) => {
      setTypedLen(charIdx);
      if (charIdx < text.length) {
        const ch = text[charIdx];
        const base =
          ch === '\n'
            ? typeSpeed * 1.8
            : ch === ' '
              ? typeSpeed * 0.7
              : typeSpeed;
        const variation = Math.round(
          (Math.cos(charIdx * 1.7) * 0.25 + 1) * base,
        );
        schedule(() => typeNext(charIdx + 1), variation);
      } else {
        runSuggestion(0);
      }
    };

    schedule(() => typeNext(1), 120);

    return () => {
      cancelled = true;
      clearTimers();
    };
  }, [
    text,
    safeCompletions,
    typeSpeed,
    streamSpeed,
    thinkDelay,
    acceptDelay,
    holdDelay,
    loop,
    active,
    reduceMotion,
  ]);

  const currentCompletion = safeCompletions[compIndex] || '';
  const currentTokens = useMemo(
    () => tokenizeGhost(currentCompletion),
    [currentCompletion],
  );
  const visibleGhost = currentTokens.slice(0, ghostTokensShown).join('');
  const typedPrefix = text.slice(0, typedLen);

  // Pick longest full string for zero-layout-shift sizer
  const sizerText = useMemo(() => {
    let best = `${text}${safeCompletions[0] || ''}`;
    for (const c of safeCompletions) {
      const candidate = `${text}${c}`;
      if (candidate.length > best.length) best = candidate;
    }
    return best;
  }, [text, safeCompletions]);

  const Tag = as;
  const isAccepted =
    phase === 'accepting' || phase === 'holding' || phase === 'selecting';
  const showGhost =
    (phase === 'streaming' || isAccepted) && visibleGhost.length > 0;
  const caretAtEnd = isAccepted;
  const caretBlink = phase === 'thinking' || phase === 'holding';

  const inlineVars = {
    '--gt-accent': accentColor,
    '--gt-ghost-opacity': ghostOpacity,
    ...(textColor ? { color: textColor } : {}),
    ...(fontFamily ? { fontFamily } : {}),
    ...(fontSize
      ? { fontSize: typeof fontSize === 'number' ? `${fontSize}px` : fontSize }
      : {}),
    ...(fontWeight ? { fontWeight } : {}),
    ...(lineHeight ? { lineHeight } : {}),
    ...(letterSpacing !== undefined
      ? {
          letterSpacing:
            typeof letterSpacing === 'number'
              ? `${letterSpacing}em`
              : letterSpacing,
        }
      : {}),
    ...style,
  };

  return (
    <Tag
      className={`ghost-type ghost-type--${align} ${className}`.trim()}
      style={inlineVars}
      {...rest}
    >
      {/* Screen readers always read the full first headline */}
      <span className="ghost-type__sr">
        {`${text}${safeCompletions[0] || ''}`.replace(/\n/g, ' ')}
      </span>

      {/* Invisible sizer prevents any vertical or horizontal layout shift while typing */}
      <span className="ghost-type__sizer" aria-hidden="true">
        {renderMultiline(sizerText)}
      </span>

      {/* Live animated layer */}
      <span className="ghost-type__live" aria-hidden="true">
        <span className="ghost-type__prefix">
          {renderMultiline(typedPrefix)}
        </span>
        {!caretAtEnd && (
          <span
            className={`ghost-type__caret ${caretBlink ? 'is-blinking' : ''}`}
          />
        )}
        {showGhost && (
          <span
            className={[
              'ghost-type__completion',
              phase === 'streaming' ? 'is-ghost' : '',
              phase === 'accepting' ? 'is-accepting' : '',
              phase === 'holding' ? 'is-accepted' : '',
              phase === 'selecting' ? 'is-selecting' : '',
            ]
              .filter(Boolean)
              .join(' ')}
          >
            {renderMultiline(visibleGhost)}
          </span>
        )}
        {caretAtEnd && !reduceMotion && (
          <span
            className={`ghost-type__caret ${caretBlink ? 'is-blinking' : ''}`}
          />
        )}
      </span>
    </Tag>
  );
}
