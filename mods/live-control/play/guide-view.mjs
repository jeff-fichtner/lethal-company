/**
 * The next stop of the route guide's course with its place, and the panel's words, from both as get_value shows them.
 * Null while the guide shows nothing; a course with no stops left has only its words.
 */
export function shown(course, words) {
  if (!course || !words) {
    return null;
  }
  const said = [words.Now, words.Next, words.Why];
  const [leg] = course.Legs;
  if (!leg) {
    return { words: said, legs: 0 };
  }
  const end = leg.Walk.Corners.at(-1);
  return {
    words: said,
    legs: course.Legs.length,
    to: leg.To,
    end: [end.X, end.Y, end.Z],
    thing: leg.Thing?.Piece.Name ?? null,
    door: leg.Door?.Number ?? null,
  };
}
