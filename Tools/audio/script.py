# FootballGame commentary script. voice: pbp (play-by-play), color (analyst), pa (stadium PA)
# event keys match MatchRunner event texts where possible.
S = []
def add(voice, event, *lines):
    for t in lines: S.append((voice, event, t))

# ---------------- PLAY-BY-PLAY ----------------
add('pbp','GAME_OPEN',
 "Good evening everybody, and welcome in. A packed house tonight, and the weather is perfect for football.",
 "We are just about ready for kickoff here. Seven on seven, wide open football, and this crowd is ready.",
 "What a night for football. Both teams are on the field, and we are set to go.")
add('pbp','SNAP',
 "Here's the snap.", "Ball is snapped.", "Quarterback takes the snap, drops back.",
 "Shotgun snap, he's looking downfield.", "Snap, and the pocket is forming.")
add('pbp','CATCH',
 "Caught, and he's got a step on his man.", "Pulled in over the middle.", "Complete, nice grab on the sideline.",
 "Hauls it in, and he turns upfield.", "Right on the money. Caught.", "Back-shoulder throw, and it's a catch.",
 "Quick slant, caught in stride.")
add('pbp','CATCH_DEEP',
 "[excited] He launches it deep, and it is caught! What a throw!",
 "[excited] Going for the home run ball, and he hauls it in!",
 "[excited] Over the top! He's behind the defense and he makes the grab!")
add('pbp','INCOMPLETE',
 "Incomplete.", "Throw is incomplete, falls to the turf.", "Pass is off the mark. Incomplete.",
 "Overthrown, incomplete.", "Low throw, can't come up with it.")
add('pbp','BROKEN UP',
 "Broken up! Great breakup by the corner.", "[excited] Knocked away at the last second!",
 "Defender gets a hand on it. Pass broken up.", "Safety comes over and swats it down.")
add('pbp','DROPPED!',
 "Dropped! He had it in his hands.", "Oh, right through the hands. Dropped.",
 "That one hits him in the numbers, and he drops it.")
add('pbp','PICKED OFF!',
 "[excited] Intercepted! Picked off!", "[excited] He threw it right to the defender! Interception!",
 "[shouting] Picked off! And he's got blockers in front of him!", "[excited] Jumped the route! That's an interception!",
 "Underthrown, and it's picked off.")
add('pbp','SACKED!',
 "[excited] Sacked! He had nowhere to go!", "Brought down behind the line. That's a sack.",
 "[excited] The pressure gets home! Quarterback is down!", "Pocket collapses, and he's sacked for a loss.",
 "Coverage sack. He held it too long.")
add('pbp','SCRAMBLE!',
 "He's flushed out, scrambling!", "Quarterback takes off running!", "Escapes the rush, and he's on the move.",
 "Nobody open, so he tucks it and runs.")
add('pbp','JUKED!',
 "[excited] Oh, what a move! He left him grabbing air!", "Shake and bake, and the defender is on the ground!",
 "[excited] He jukes one, and he's still going!", "Nasty cut. Made him miss.")
add('pbp','BIG HIT!',
 "[shouting] Oh! What a hit!", "[excited] He got absolutely leveled!", "[excited] Boom! You felt that one up here!",
 "[shouting] Big collision over the middle!", "[excited] Lights out hit! He did not see that coming!")
add('pbp','GANG TACKLE',
 "Gang tackle. Everybody gets in on that one.", "Swarmed by the defense.", "Three of them bring him down.",
 "Nowhere to go. He's buried under a pile.")
add('pbp','TACKLE',
 "Brought down.", "Tackled after a short gain.", "Wrapped up, and he goes down.", "Pushed out of bounds.",
 "Stopped right there.", "Good open-field tackle.")
add('pbp','BIG_GAIN',
 "[excited] He's got room to run! Still going!", "[excited] Breaks free! Look at him go!",
 "He's into the secondary, chunk play here.", "[excited] Nobody's going to catch him from behind!")
add('pbp','LOSS',
 "Dropped for a loss.", "Met in the backfield. Loss on the play.", "Going backwards on that one.")
add('pbp','FIRST DOWN',
 "That'll be a first down.", "Moves the chains.", "And that's enough for the first down.",
 "First down, and the drive continues.", "Picks up the first down with room to spare.")
add('pbp','FIRST AND GOAL',
 "First and goal.", "First and goal, and they're knocking on the door.", "Inside the ten. First and goal.")
add('pbp','DOWN_2',
 "Second down.", "Second and long here.", "Second and short.")
add('pbp','DOWN_3',
 "Third down.", "Third and long. Big play here.", "Third and short. Do they run it?", "Third down, and this crowd is loud.")
add('pbp','DOWN_4',
 "Fourth down. They're going for it.", "Fourth and the game on the line. Here we go.", "Fourth down. Gotta have it.")
add('pbp','RED_ZONE',
 "Into the red zone.", "They're in scoring territory now.")
add('pbp','TOUCHDOWN!',
 "[shouting] Touchdown!", "[shouting] He's in! Touchdown!", "[shouting] Into the end zone! Touchdown!",
 "[shouting] Thirty, twenty, ten, he is gone! Touchdown!", "[shouting] Nobody's going to stop him! Touchdown!",
 "[excited] Caught in the end zone! Touchdown!", "[excited] Dives across the goal line! Touchdown!",
 "[shouting] Pick six! He takes it all the way back!")
add('pbp','TURNOVER',
 "[excited] Turnover! The ball changes hands!", "[excited] Fumble! And the defense recovers!",
 "That's a costly turnover.")
add('pbp','TURNOVER ON DOWNS',
 "Turnover on downs!", "Stopped short. Turnover on downs.", "[excited] The defense holds! Turnover on downs!")
add('pbp','THROWN AWAY',
 "Throws it away.", "Nothing there, he throws it out of bounds.", "Smart play. He just gets rid of it.")
add('pbp','SAFETY!',
 "[shouting] Tackled in the end zone! That's a safety!", "[excited] Safety! Two points for the defense!")
add('pbp','HALFTIME',
 "And that's the half. We'll be right back.", "The teams head to the locker room. Halftime.")
add('pbp','FINAL',
 "And that's the ball game.", "The clock hits zero. That's your final.", "[excited] It's over! What a game!")
add('pbp','TWO_MINUTE',
 "Under two minutes to go. Time to hurry.", "The clock is now a factor.")
add('pbp','CLOSE_LATE',
 "One score game, late. You can feel the tension.", "Everybody in the building is on their feet.")

# ---------------- COLOR ANALYST ----------------
add('color','GAME_OPEN',
 "The key tonight is simple. Win your matchups on the outside, and protect the football.",
 "In seven on seven, there's nowhere to hide. Every mistake gets exposed.")
add('color','CATCH',
 "Great route there. He sold the outside, then broke it back in.", "That's pitch and catch. Easy money.",
 "Timing and trust. The ball was out before he made his cut.")
add('color','CATCH_DEEP',
 "That is a perfect ball. Dropped it right in the bucket.", "The safety bit on the play fake, and that's all it took.")
add('color','INCOMPLETE',
 "He's gotta be on the same page with his receiver there.", "Just a little too much on that one.")
add('color','BROKEN UP',
 "Textbook coverage. He played through the hands.", "That corner was in his hip pocket the whole way.")
add('color','DROPPED!',
 "He was thinking about running before he caught it.", "You've got to make that catch. That's a play you make every day in practice.")
add('color','PICKED OFF!',
 "He stared that receiver down the whole way, and the defense read his eyes.",
 "That's a throw he'd love to have back.", "Great instincts by the defender. He knew exactly what was coming.")
add('color','SACKED!',
 "The protection broke down right up the middle.", "That edge rusher has been a problem all night.",
 "He held onto it way too long. You have to get rid of the football there.")
add('color','SCRAMBLE!',
 "When the play breaks down, that's when he's at his most dangerous.", "You can't let him get outside the pocket.")
add('color','JUKED!',
 "He broke his ankles! I'm going to need to see that one again.", "That's pure elusiveness. You can't teach that.")
add('color','BIG HIT!',
 "[laughs] Oh, he's going to feel that one tomorrow morning.", "That's the kind of hit that changes a game.",
 "He was waiting on that ball. Timed it perfectly.", "Wow. That's football right there.")
add('color','GANG TACKLE',
 "That's effort. Everybody flying to the football.", "Eleven hats to the ball. Well, seven in this case.")
add('color','FIRST DOWN',
 "That's a big conversion. Keeps the drive alive.", "They're starting to find a rhythm now.")
add('color','DOWN_3',
 "This is the money down right here.", "Watch the blitz on this one. I think they bring pressure.")
add('color','DOWN_4',
 "Gutsy call. I love it.", "This is the game right here. Whoever wins this snap wins the game.")
add('color','TOUCHDOWN!',
 "What a drive. They made that look easy.", "You can't cover that. That's a perfect play call.",
 "That's what playmakers do. They make plays.", "The defense never had a chance on that one.",
 "And just like that, momentum has completely shifted.")
add('color','TURNOVER',
 "You cannot give away possessions like that.", "That's a game changer right there.")
add('color','TURNOVER ON DOWNS',
 "Huge stand by the defense. They wanted that one.", "That's a statement from this defense.")
add('color','SAFETY!',
 "That doesn't happen very often. Two points and the ball.")
add('color','HALFTIME',
 "A lot to talk about at the half. Both coaches have some adjustments to make.",
 "If you're the defense, you've got to tighten things up in the second half.")
add('color','FINAL',
 "What a performance. That was fun to watch.", "They earned that one. Played four quarters of football.")
add('color','BLOWOUT',
 "This one is getting away from them in a hurry.")
add('color','CLOSE_LATE',
 "This is why you watch. This is what it's all about.", "Execution. That's all that matters right now.")

# ---------------- STADIUM PA ----------------
add('pa','PA_WELCOME', "Ladies and gentlemen, welcome to tonight's game! Please rise and make some noise!")
add('pa','FIRST DOWN', "That's another home team first down!", "First down!")
add('pa','TOUCHDOWN!', "Touchdown!", "Touchdown, home team!")
add('pa','DOWN_3', "Third down! Make some noise!")
add('pa','PA_DEFENSE', "Defense! Defense!")
add('pa','HALFTIME', "Ladies and gentlemen, that is the end of the first half.")
add('pa','FINAL', "Final score! Thank you for joining us, and drive home safely!")
add('pa','TWO_MINUTE', "Two minutes remaining in the game.")
