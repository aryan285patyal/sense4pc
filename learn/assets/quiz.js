/*
 * Quiz: multiple choice with immediate feedback.
 *
 *   Quiz.mount(el, [{ q: 'stem (HTML ok)', options: ['..','..','..','..'], answer: 1, why: 'HTML' }, ...])
 *
 * Write every option with the same word count, and vary which position is correct.
 * A first-try correct answer counts toward the score. A wrong pick stays marked and
 * the learner can try again. The explanation appears once they find the right answer.
 */
(function () {
  function mount(el, questions) {
    el.classList.add('quiz');
    let firstTry = 0, done = 0;
    const score = document.createElement('p');
    score.className = 'score';
    const update = () => { score.textContent = `${done}/${questions.length} answered · ${firstTry} right on the first try`; };

    questions.forEach((item, qi) => {
      const box = document.createElement('div');
      box.className = 'q';
      box.innerHTML = `<p class="stem"><strong>${qi + 1}.</strong> ${item.q}</p><div class="opts"></div><div class="why" hidden></div>`;
      const opts = box.querySelector('.opts');
      const why = box.querySelector('.why');
      let missed = false;
      item.options.forEach((text, oi) => {
        const b = document.createElement('button');
        b.className = 'opt';
        b.type = 'button';
        b.innerHTML = text;
        b.addEventListener('click', () => {
          if (oi === item.answer) {
            b.classList.add('picked-right');
            opts.querySelectorAll('button').forEach(x => (x.disabled = true));
            why.hidden = false;
            why.innerHTML = (missed ? '' : '<strong>Right.</strong> ') + item.why;
            if (!missed) firstTry++;
            done++;
            update();
          } else {
            missed = true;
            b.classList.add('picked-wrong');
            b.disabled = true;
          }
        });
        opts.appendChild(b);
      });
      el.appendChild(box);
    });
    el.appendChild(score);
    update();
  }
  window.Quiz = { mount };
})();
