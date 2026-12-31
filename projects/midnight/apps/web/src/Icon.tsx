const paths = {
  muted: 'M11 4 5.8 8.5H2.5v7h3.3L11 20ZM16 10l5 5m0-5-5 5',
  sound: 'M11 4 5.8 8.5H2.5v7h3.3L11 20ZM15 8.5a5 5 0 0 1 0 7M18.3 5a9.4 9.4 0 0 1 0 14',
  expand: 'M9 4H4v5m11-5h5v5M4 15v5h5m11-5v5h-5',
  contract: 'M4 9h5V4m11 5h-5V4M9 20v-5H4m11 5v-5h5',
  share:
    'M12 15V2m-4.5 4.5L12 2l4.5 4.5M7 10H5a1.5 1.5 0 0 0-1.5 1.5v8A1.5 1.5 0 0 0 5 21h14a1.5 1.5 0 0 0 1.5-1.5v-8A1.5 1.5 0 0 0 19 10h-2',
  play: 'M6 4.5Q6 2 8.3 3.3l12.2 7.45q2 1.25 0 2.5L8.3 20.7Q6 22 6 19.5Z',
  close: 'M5 5l14 14M19 5 5 19',
  flare: 'M10 4c0 5 2.5 8 7 8-4.5 0-7 3-7 8 0-5-2.5-8-7-8 4.5 0 7-3 7-8ZM19 2v6m-3-3h6m-2 12v4m-2-2h4',
};

export function Icon({ name }: { name: keyof typeof paths }) {
  return (
    <svg
      className="icon"
      aria-hidden="true"
      viewBox="0 0 24 24"
      stroke="currentColor"
      strokeWidth={name === 'play' ? 0 : 1.65}
      strokeLinejoin="round"
      strokeLinecap="round"
      fill={name === 'play' ? 'currentColor' : 'none'}
    >
      <path d={paths[name]} />
    </svg>
  );
}
